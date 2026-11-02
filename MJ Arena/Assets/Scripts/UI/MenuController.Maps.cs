using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    // The map window (MAP_PLAN.md): a card per map with a neon icon and its name. For now only the sprint has
    // a choice; the same window will list full-track maps once there are more than one.
    public partial class MenuController
    {
        RectTransform mapPicker;
        readonly List<Button> mapButtons = new List<Button>();   // the "MAP · NAME" buttons on the set-up screens

        void BuildMapPicker()
        {
            mapPicker = NeonUI.Node("MapPicker", root);
            NeonUI.Stretch(mapPicker);
            var dim = NeonUI.Img(mapPicker, "Dim", null, new Color(0f, 0f, 0.02f, 0.82f), false);
            NeonUI.Stretch(dim.rectTransform);
            dim.raycastTarget = true;   // taps outside the cards don't reach the screen below
            NeonUI.Label(mapPicker, "CHOOSE A SPRINT MAP", NeonUI.Display, 24, NeonUI.TextColor, TextAnchor.MiddleCenter,
                NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -40), new Vector2(600, 40));
            int n = Maps.Count(true);
            const float w = 210f, gap = 24f;
            for (int i = 0; i < n; i++)
            {
                int map = i;
                float x = (i - (n - 1) * 0.5f) * (w + gap);
                var card = NeonUI.Button(mapPicker, "", ButtonStyle.Ghost, 14, NeonUI.Center, NeonUI.Center, new Vector2(x, 0), new Vector2(w, 190));
                card.onClick.AddListener(() => PickMap(map));
                var icon = NeonUI.Node("Icon", card.transform);
                NeonUI.Place(icon, NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -14), new Vector2(170, 120));
                icon.gameObject.AddComponent<CanvasRenderer>();   // code-made graphics need one
                var g = icon.gameObject.AddComponent<UIMapIcon>();
                g.map = map;
                g.raycastTarget = false;
                var name = NeonUI.Label(card.transform, Maps.Name(true, map), NeonUI.Display, 15, NeonUI.TextColor, TextAnchor.MiddleCenter,
                    NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(0, 14), new Vector2(w - 16, 26));
                name.raycastTarget = false;
            }
            var close = NeonUI.Button(mapPicker, "CLOSE", ButtonStyle.Secondary, 16, NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(0, 20), new Vector2(160, 44), Sfx.Back);
            close.onClick.AddListener(() => mapPicker.gameObject.SetActive(false));
            mapPicker.gameObject.SetActive(false);
        }

        void OpenMapPicker()
        {
            mapPicker.SetAsLastSibling();
            mapPicker.gameObject.SetActive(true);
        }

        void PickMap(int map)
        {
            Maps.SprintChoice = map;
            mapPicker.gameObject.SetActive(false);
            RefreshMapButtons();
        }

        /// <summary>A "MAP · NAME" button that opens the map window (shown on a set-up screen while a sprint is picked).</summary>
        Button MapButton(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var b = NeonUI.Button(parent, "", ButtonStyle.Ghost, 13, anchor, anchor, pos, size);
            b.onClick.AddListener(OpenMapPicker);
            mapButtons.Add(b);
            RefreshMapButtons();
            return b;
        }

        void RefreshMapButtons()
        {
            string text = "MAP  ·  " + Maps.Name(true, Maps.SprintChoice);
            foreach (var b in mapButtons) if (b != null) NeonUI.SetText(b, text);
        }
    }

    /// <summary>A map's neon icon in the map window.</summary>
    public class UIMapIcon : MaskableGraphic
    {
        public int map;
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
            else
            {
                // NEON DASH: a cyan straight with speed chevrons and a stickman-like streak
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
