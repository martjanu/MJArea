using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    /// <summary>
    /// A small stopwatch (the fonts have no such glyph): shown after the name of whoever holds the match's fastest
    /// single run (developer 2026-12-01). `NeonUI.SetFastest` places it after the text's visible end (and its crown).
    /// </summary>
    public class UIStopwatch : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            Color32 c = color;
            float s = Mathf.Min(r.width, r.height);
            Vector2 o = new Vector2(r.center.x, r.yMin + s * 0.44f);
            float rad = s * 0.4f, w = s * 0.11f;
            // the dial: a ring of quads
            const int n = 20;
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                Vector2 d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)), d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                Quad(vh, c, o + d0 * rad, o + d1 * rad, o + d1 * (rad - w), o + d0 * (rad - w));
            }
            // the button on top and the hand (pointing up-right)
            Quad(vh, c, o + new Vector2(-w, rad), o + new Vector2(w, rad), o + new Vector2(w, rad + w * 1.6f), o + new Vector2(-w, rad + w * 1.6f));
            Vector2 tip = o + new Vector2(0.55f, 0.6f).normalized * (rad - w * 1.6f);
            Vector2 side = new Vector2(-(tip - o).y, (tip - o).x).normalized * w * 0.45f;
            Quad(vh, c, o - side, o + side, tip + side, tip - side);
        }

        static void Quad(VertexHelper vh, Color32 c, Vector2 a, Vector2 b, Vector2 d, Vector2 e)
        {
            int i = vh.currentVertCount;
            vh.AddVert(a, c, Vector4.zero); vh.AddVert(b, c, Vector4.zero); vh.AddVert(d, c, Vector4.zero); vh.AddVert(e, c, Vector4.zero);
            vh.AddTriangle(i, i + 1, i + 2); vh.AddTriangle(i, i + 2, i + 3);
        }
    }

    public static partial class NeonUI
    {
        /// <summary>The match's fastest single run: a yellow stopwatch right after the name (after its crown, if any).</summary>
        public static void SetFastest(Text t, bool on)
        {
            if (t == null) return;
            var tr = t.transform.Find("Fastest");
            if (!on)
            {
                if (tr != null && tr.gameObject.activeSelf) tr.gameObject.SetActive(false);
                return;
            }
            if (tr == null)
            {
                var rt = Node("Fastest", t.transform);
                rt.gameObject.AddComponent<CanvasRenderer>();
                rt.gameObject.AddComponent<UIStopwatch>().raycastTarget = false;
                tr = rt;
            }
            tr.gameObject.SetActive(true);
            tr.GetComponent<UIStopwatch>().color = Yellow;
            var srt = (RectTransform)tr;
            float size = t.fontSize * 0.95f;
            srt.anchorMin = srt.anchorMax = new Vector2(0f, 0.5f);
            srt.pivot = new Vector2(0f, 0.5f);
            srt.sizeDelta = new Vector2(size, size);
            float width = t.rectTransform.rect.width, text = Mathf.Min(t.preferredWidth, width);
            float x;
            switch (t.alignment)
            {
                case TextAnchor.UpperCenter: case TextAnchor.MiddleCenter: case TextAnchor.LowerCenter: x = width * 0.5f + text * 0.5f; break;
                case TextAnchor.UpperRight: case TextAnchor.MiddleRight: case TextAnchor.LowerRight: x = width; break;
                default: x = text; break;
            }
            var crown = t.transform.Find("Crown");
            if (crown != null && crown.gameObject.activeSelf) x += ((RectTransform)crown).sizeDelta.x + 5f;
            srt.anchoredPosition = new Vector2(x + 6f, 0f);
        }
    }
}
