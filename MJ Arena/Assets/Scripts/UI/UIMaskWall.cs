using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    /// <summary>
    /// SPARTAN fog, "Shadow of the Persian Empire": the fog's leading edge is a column of gold Immortal masks
    /// (a smooth oval with two narrow eye slits) between upright Persian spear tips, swaying slowly as if an army
    /// marched inside; now and then a mask's eyes flicker violet-white. A thin violet glow line runs down the edge.
    /// Drawn as one UI mesh.
    /// </summary>
    public class UIMaskWall : MaskableGraphic
    {
        public int count = 7;
        float t;

        static readonly Color Gold = new Color(1f, 0.79f, 0.29f, 1f), Violet = new Color(0.62f, 0.35f, 1f, 1f),
            Eyes = new Color(0.9f, 0.82f, 1f, 1f), MaskFill = new Color(0.25f, 0.1f, 0.35f, 1f);

        void Update()
        {
            t += Time.unscaledDeltaTime;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            // the violet edge line
            Bar(vh, new Vector2(r.xMin, r.yMin), new Vector2(r.xMin, r.yMax), 3f, Violet);
            float step = r.height / count, rad = Mathf.Min(r.width * 0.35f, step * 0.32f);
            for (int i = 0; i < count; i++)
            {
                float sway = Mathf.Sin(t * 1.4f + i * 0.9f) * rad * 0.25f;
                Vector2 c = new Vector2(r.center.x + sway, r.yMin + (i + 0.5f) * step);
                // the mask: a dark fill, a gold oval outline, two narrow slit eyes
                Oval(vh, c, rad * 0.75f, rad, MaskFill, 0f);
                Oval(vh, c, rad * 0.75f, rad, Gold, rad * 0.14f);
                bool flicker = Mathf.Repeat(t * 0.7f + i * 0.37f, 3f) < 0.18f;
                Color e = flicker ? Eyes : new Color(0.55f, 0.3f, 0.8f, 1f);
                Bar(vh, c + new Vector2(-rad * 0.45f, rad * 0.2f), c + new Vector2(-rad * 0.1f, rad * 0.12f), rad * 0.1f, e);
                Bar(vh, c + new Vector2(rad * 0.1f, rad * 0.12f), c + new Vector2(rad * 0.45f, rad * 0.2f), rad * 0.1f, e);
                // an upright spear tip between this mask and the next
                if (i == count - 1) continue;
                Vector2 s = new Vector2(r.center.x + rad * 0.9f + sway * 0.6f, r.yMin + (i + 1f) * step);
                Bar(vh, s + new Vector2(0f, -step * 0.2f), s + new Vector2(0f, step * 0.08f), rad * 0.08f, new Color(0.8f, 0.5f, 0.2f, 1f));
                Tri(vh, s + new Vector2(-rad * 0.15f, step * 0.08f), s + new Vector2(rad * 0.15f, step * 0.08f), s + new Vector2(0f, step * 0.25f), Gold);
            }
        }

        /// <summary>A filled oval (ring = 0) or an oval outline `ring` thick.</summary>
        static void Oval(VertexHelper vh, Vector2 c, float rx, float ry, Color col, float ring)
        {
            int s = vh.currentVertCount;
            Color32 c32 = col;
            const int n = 22;
            if (ring <= 0f)
            {
                vh.AddVert(c, c32, Vector4.zero);
                for (int i = 0; i <= n; i++) { float a = i * Mathf.PI * 2f / n; vh.AddVert(c + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry), c32, Vector4.zero); }
                for (int i = 0; i < n; i++) vh.AddTriangle(s, s + 1 + i, s + 2 + i);
                return;
            }
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                vh.AddVert(c + new Vector2(d.x * (rx - ring), d.y * (ry - ring)), c32, Vector4.zero);
                vh.AddVert(c + new Vector2(d.x * rx, d.y * ry), c32, Vector4.zero);
            }
            for (int i = 0; i < n; i++)
            {
                int k = s + i * 2;
                vh.AddTriangle(k, k + 1, k + 3);
                vh.AddTriangle(k, k + 3, k + 2);
            }
        }

        static void Tri(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Color col)
        {
            int s = vh.currentVertCount;
            Color32 c32 = col;
            vh.AddVert(a, c32, Vector4.zero); vh.AddVert(b, c32, Vector4.zero); vh.AddVert(c, c32, Vector4.zero);
            vh.AddTriangle(s, s + 1, s + 2);
        }

        static void Bar(VertexHelper vh, Vector2 a, Vector2 b, float w, Color col)
        {
            Vector2 n = new Vector2(-(b - a).y, (b - a).x).normalized * w * 0.5f;
            int s = vh.currentVertCount;
            Color32 c32 = col;
            vh.AddVert(a + n, c32, Vector4.zero); vh.AddVert(b + n, c32, Vector4.zero);
            vh.AddVert(b - n, c32, Vector4.zero); vh.AddVert(a - n, c32, Vector4.zero);
            vh.AddTriangle(s, s + 1, s + 2); vh.AddTriangle(s, s + 2, s + 3);
        }
    }
}
