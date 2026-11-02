using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    // The map window (MAP_PLAN.md): one button on CREATE / BOT MATCH / PRACTICE opens a window with a card per map
    // (a neon icon, the map's name and its track: NEON GAUNTLET 2.5 km, NEON DASH and DARK MAGE CASTLE 1 km sprints).
    // Picking a map picks its track too, so more maps and modes just mean more cards.
    public partial class MenuController
    {
        RectTransform picker, pickerCards;
        Text pickerTitle;
        // the map buttons on the set-up screens, each with how to read and set that screen's track
        readonly List<Button> mapButtons = new List<Button>();
        readonly List<System.Func<bool>> mapButtonSprint = new List<System.Func<bool>>();

        /// <summary>Every map you can pick, in the window's order: (sprint track?, map of that track).</summary>
        static readonly bool[] EntrySprint = { false, true, true };
        static readonly int[] EntryMap = { Maps.NeonGauntlet, Maps.NeonDash, Maps.DarkMageCastle };

        static string EntryName(int e) { return Maps.Name(EntrySprint[e], EntryMap[e]); }
        static string EntryTrack(int e) { return EntrySprint[e] ? "SPRINT 1 KM" : "FULL 2.5 KM"; }
        static int EntryIcon(int e) { return EntrySprint[e] ? EntryMap[e] : UIMapIcon.Gauntlet; }
        static int EntryOf(bool sprint)
        {
            for (int e = 0; e < EntrySprint.Length; e++)
                if (EntrySprint[e] == sprint && (!sprint || EntryMap[e] == Maps.SprintChoice)) return e;
            return 0;
        }

        const string MapPickedKey = "MJArena.MapPicked";
        /// <summary>A map was ever picked: until then the buttons say CHOOSE MAP.</summary>
        static bool MapPicked { get { return PlayerPrefs.GetInt(MapPickedKey, 0) == 1; } }

        void BuildMapPicker()
        {
            picker = NeonUI.Node("MapPicker", root);
            NeonUI.Stretch(picker);
            var dim = NeonUI.Img(picker, "Dim", null, new Color(0f, 0f, 0.02f, 0.82f), false);
            NeonUI.Stretch(dim.rectTransform);
            dim.raycastTarget = true;   // taps outside the cards don't reach the screen below
            pickerTitle = NeonUI.Label(picker, "CHOOSE A MAP", NeonUI.Display, 24, NeonUI.TextColor, TextAnchor.MiddleCenter,
                NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -40), new Vector2(600, 40));
            pickerCards = NeonUI.Node("Cards", picker);
            NeonUI.Stretch(pickerCards);
            var close = NeonUI.Button(picker, "CLOSE", ButtonStyle.Secondary, 16, NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(0, 20), new Vector2(160, 44), Sfx.Back);
            close.onClick.AddListener(() => picker.gameObject.SetActive(false));
            picker.gameObject.SetActive(false);
        }

        /// <summary>Opens the map window; the current map's card is lit. `pick` gets the sprint flag of the chosen map.</summary>
        void OpenMapPicker(bool sprintNow, System.Action<bool> pick)
        {
            for (int c = pickerCards.childCount - 1; c >= 0; c--) Destroy(pickerCards.GetChild(c).gameObject);
            int n = EntrySprint.Length, current = MapPicked ? EntryOf(sprintNow) : -1;
            const float w = 200f, gap = 18f;
            for (int i = 0; i < n; i++)
            {
                int e = i;
                float x = (i - (n - 1) * 0.5f) * (w + gap);
                var card = NeonUI.Button(pickerCards, "", ButtonStyle.Ghost, 14, NeonUI.Center, NeonUI.Center, new Vector2(x, 0), new Vector2(w, 200));
                NeonUI.SetToggle(card, i == current);
                card.onClick.AddListener(() =>
                {
                    picker.gameObject.SetActive(false);
                    if (EntrySprint[e]) Maps.SprintChoice = EntryMap[e];
                    PlayerPrefs.SetInt(MapPickedKey, 1);
                    PlayerPrefs.Save();
                    pick(EntrySprint[e]);
                    RefreshMapButtons();
                });
                var icon = NeonUI.Node("Icon", card.transform);
                NeonUI.Place(icon, NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -14), new Vector2(160, 112));
                icon.gameObject.AddComponent<CanvasRenderer>();   // code-made graphics need one
                var g = icon.gameObject.AddComponent<UIMapIcon>();
                g.map = EntryIcon(i);
                g.raycastTarget = false;
                var name = NeonUI.Label(card.transform, EntryName(i), NeonUI.Display, 14, NeonUI.TextColor, TextAnchor.MiddleCenter,
                    NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(0, 34), new Vector2(w - 12, 24));
                name.raycastTarget = false;
                var track = NeonUI.Label(card.transform, EntryTrack(i), NeonUI.Body, 12, NeonUI.Muted, TextAnchor.MiddleCenter,
                    NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(0, 12), new Vector2(w - 12, 20));
                track.raycastTarget = false;
            }
            picker.SetAsLastSibling();
            picker.gameObject.SetActive(true);
        }

        /// <summary>The map button of a set-up screen: "CHOOSE MAP" until a map has been picked, then its icon and
        /// name. `sprint` reads the screen's track, `setSprint` sets it when a map is picked.</summary>
        Button MapButton(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, System.Func<bool> sprint, System.Action<bool> setSprint)
        {
            var b = NeonUI.Button(parent, "CHOOSE MAP", ButtonStyle.Ghost, 13, anchor, anchor, pos, size);
            var icon = NeonUI.Node("MapIcon", b.transform);
            NeonUI.Place(icon, NeonUI.MidLeft, NeonUI.MidLeft, new Vector2(8, 0), new Vector2(size.y * 1.3f, size.y - 8));
            icon.gameObject.AddComponent<CanvasRenderer>();   // code-made graphics need one
            icon.gameObject.AddComponent<UIMapIcon>().raycastTarget = false;
            b.onClick.AddListener(() => OpenMapPicker(sprint(), setSprint));
            mapButtons.Add(b);
            mapButtonSprint.Add(sprint);
            return b;
        }

        /// <summary>Shows each screen's map (or CHOOSE MAP) on its button.</summary>
        void RefreshMapButtons()
        {
            bool picked = MapPicked;
            for (int i = 0; i < mapButtons.Count; i++)
            {
                var b = mapButtons[i];
                if (b == null) continue;
                int e = EntryOf(mapButtonSprint[i]());
                var label = NeonUI.LabelOf(b);
                NeonUI.SetText(label, picked ? EntryName(e) : "CHOOSE MAP");
                var g = b.GetComponentInChildren<UIMapIcon>(true);
                if (g != null) { g.gameObject.SetActive(picked); g.map = EntryIcon(e); }
                // the name moves right of the icon when there is one
                if (label != null) label.rectTransform.offsetMin = new Vector2(picked ? b.GetComponent<RectTransform>().rect.height * 1.3f + 10f : 0f, label.rectTransform.offsetMin.y);
            }
        }
    }

    /// <summary>A map's neon icon (the map window and the map buttons).</summary>
    public class UIMapIcon : MaskableGraphic
    {
        public int map;   // Maps.NeonDash / DarkMageCastle, or Gauntlet (the full track)
        public const int Gauntlet = 100;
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
            if (map == Maps.DarkMageCastle)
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
