using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    /// <summary>
    /// DARK MAGE fog: dark flames licking out of the fog's edge (a vertical strip on the screen). Each tongue
    /// is a light-blue flame with a dark-blue core, flickering every frame.
    /// </summary>
    public class UIFlames : MaskableGraphic
    {
        const int Tongues = 16;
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
            float step = r.height / Tongues;
            for (int i = 0; i < Tongues; i++)
            {
                float y = r.yMin + (i + 0.5f) * step;
                float len = 30f + 40f * Mathf.Abs(Mathf.Sin(t * 6f + i * 1.7f)) + Random.Range(0f, 10f);
                float sway = Mathf.Sin(t * 9f + i) * step * 0.4f;
                // the tongue points left, out of the fog; base on the edge (x = rect's right side)
                Vector2 b0 = new Vector2(r.xMax, y - step * 0.7f), b1 = new Vector2(r.xMax, y + step * 0.7f);
                Vector2 tip = new Vector2(r.xMax - len, y + sway);
                Tri(vh, b0, b1, tip, new Color(Cosmetics.DarkLight.r, Cosmetics.DarkLight.g, Cosmetics.DarkLight.b, 0.85f));
                Vector2 c0 = Vector2.Lerp(b0, tip, 0.25f), c1 = Vector2.Lerp(b1, tip, 0.25f);
                Tri(vh, new Vector2(r.xMax, c0.y), new Vector2(r.xMax, c1.y), Vector2.Lerp(new Vector2(r.xMax, y), tip, 0.7f), new Color(0.04f, 0.05f, 0.16f, 1f));
            }
        }

        static void Tri(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Color col)
        {
            int s = vh.currentVertCount;
            Color32 c32 = col;
            vh.AddVert(a, c32, Vector4.zero);
            vh.AddVert(b, c32, Vector4.zero);
            vh.AddVert(c, c32, Vector4.zero);
            vh.AddTriangle(s, s + 1, s + 2);
        }
    }
}
