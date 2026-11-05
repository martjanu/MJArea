using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    /// <summary>
    /// A small filled crown (the fonts have no crown glyph): the last ranked season's top 3 wear one after their name
    /// (gold = CHAMPION, silver, bronze). `NeonUI.SetCrown` places it right after a Text's visible end.
    /// </summary>
    public class UICrown : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            Color32 c = color;
            float x0 = r.xMin, x1 = r.xMax, y0 = r.yMin, w = r.width, h = r.height;
            float band = y0 + h * 0.32f;
            // the band
            Quad(vh, c, new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, band), new Vector2(x0, band));
            // three spikes, the middle one tallest
            Tri(vh, c, new Vector2(x0, band), new Vector2(x0 + w * 0.34f, band), new Vector2(x0, y0 + h * 0.92f));
            Tri(vh, c, new Vector2(x0 + w * 0.22f, band), new Vector2(x0 + w * 0.78f, band), new Vector2(x0 + w * 0.5f, r.yMax));
            Tri(vh, c, new Vector2(x1 - w * 0.34f, band), new Vector2(x1, band), new Vector2(x1, y0 + h * 0.92f));
        }

        static void Quad(VertexHelper vh, Color32 c, Vector2 a, Vector2 b, Vector2 d, Vector2 e)
        {
            int i = vh.currentVertCount;
            vh.AddVert(a, c, Vector4.zero); vh.AddVert(b, c, Vector4.zero); vh.AddVert(d, c, Vector4.zero); vh.AddVert(e, c, Vector4.zero);
            vh.AddTriangle(i, i + 1, i + 2); vh.AddTriangle(i, i + 2, i + 3);
        }

        static void Tri(VertexHelper vh, Color32 c, Vector2 a, Vector2 b, Vector2 d)
        {
            int i = vh.currentVertCount;
            vh.AddVert(a, c, Vector4.zero); vh.AddVert(b, c, Vector4.zero); vh.AddVert(d, c, Vector4.zero);
            vh.AddTriangle(i, i + 1, i + 2);
        }
    }

    public static partial class NeonUI
    {
        /// <summary>Shows a crown (1 gold, 2 silver, 3 bronze; 0 none) right after the text's visible end.</summary>
        public static void SetCrown(Text t, int crown)
        {
            if (t == null) return;
            var tr = t.transform.Find("Crown");
            if (crown <= 0 || crown > 3)
            {
                if (tr != null && tr.gameObject.activeSelf) tr.gameObject.SetActive(false);
                return;
            }
            UICrown g;
            if (tr == null)
            {
                var rt = Node("Crown", t.transform);
                rt.gameObject.AddComponent<CanvasRenderer>();
                g = rt.gameObject.AddComponent<UICrown>();
                g.raycastTarget = false;
                tr = rt;
            }
            else g = tr.GetComponent<UICrown>();
            tr.gameObject.SetActive(true);
            g.color = Ranked.CrownColors[crown];
            var crt = (RectTransform)tr;
            float size = t.fontSize * 0.85f;
            crt.anchorMin = crt.anchorMax = new Vector2(0f, 0.5f);
            crt.pivot = new Vector2(0f, 0.5f);
            crt.sizeDelta = new Vector2(size * 1.25f, size);
            float width = t.rectTransform.rect.width, text = Mathf.Min(t.preferredWidth, width);
            float x;
            switch (t.alignment)
            {
                case TextAnchor.UpperCenter: case TextAnchor.MiddleCenter: case TextAnchor.LowerCenter: x = width * 0.5f + text * 0.5f; break;
                case TextAnchor.UpperRight: case TextAnchor.MiddleRight: case TextAnchor.LowerRight: x = width; break;
                default: x = text; break;
            }
            crt.anchoredPosition = new Vector2(x + 5f, size * 0.05f);
        }
    }
}
