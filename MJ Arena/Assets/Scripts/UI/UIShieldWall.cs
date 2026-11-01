using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    /// <summary>
    /// SPARTAN: round shields (red disc, gold rim, gold lambda) drawn as one UI mesh - a column of them standing
    /// as a wall along the fog's edge, or a single big one behind the GO countdown number. They bob a little.
    /// </summary>
    public class UIShieldWall : MaskableGraphic
    {
        /// <summary>Shields stacked down the rect (1 = one big shield filling it).</summary>
        public int count = 1;
        public bool bob = true;
        /// <summary>Draw the gold lambda (off behind the GO number, which takes its place).</summary>
        public bool lambda = true;
        float t;

        void Update()
        {
            if (!bob) return;
            t += Time.unscaledDeltaTime;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            float step = r.height / count, rad = Mathf.Min(r.width * 0.5f, step * 0.55f);
            for (int i = 0; i < count; i++)
            {
                Vector2 c = new Vector2(r.center.x + (bob ? Mathf.Sin(t * 2f + i * 1.3f) * rad * 0.06f : 0f), r.yMin + (i + 0.5f) * step);
                Disc(vh, c, rad * 0.9f, Cosmetics.SpartaRed);
                Ring(vh, c, rad * 0.86f, rad, new Color(1f, 0.79f, 0.29f, 1f));
                if (!lambda) continue;
                Bar(vh, c + new Vector2(-rad * 0.42f, -rad * 0.42f), c + new Vector2(0f, rad * 0.5f), rad * 0.12f, new Color(1f, 0.85f, 0.4f, 1f));
                Bar(vh, c + new Vector2(rad * 0.42f, -rad * 0.42f), c + new Vector2(0f, rad * 0.5f), rad * 0.12f, new Color(1f, 0.85f, 0.4f, 1f));
            }
        }

        static void Disc(VertexHelper vh, Vector2 c, float r, Color col)
        {
            int s = vh.currentVertCount;
            Color32 c32 = col;
            vh.AddVert(c, c32, Vector4.zero);
            const int n = 20;
            for (int i = 0; i <= n; i++) { float a = i * Mathf.PI * 2f / n; vh.AddVert(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, c32, Vector4.zero); }
            for (int i = 0; i < n; i++) vh.AddTriangle(s, s + 1 + i, s + 2 + i);
        }

        static void Ring(VertexHelper vh, Vector2 c, float r0, float r1, Color col)
        {
            int s = vh.currentVertCount;
            Color32 c32 = col;
            const int n = 24;
            for (int i = 0; i <= n; i++)
            {
                var d = new Vector2(Mathf.Cos(i * Mathf.PI * 2f / n), Mathf.Sin(i * Mathf.PI * 2f / n));
                vh.AddVert(c + d * r0, c32, Vector4.zero);
                vh.AddVert(c + d * r1, c32, Vector4.zero);
            }
            for (int i = 0; i < n; i++)
            {
                int k = s + i * 2;
                vh.AddTriangle(k, k + 1, k + 3);
                vh.AddTriangle(k, k + 3, k + 2);
            }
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
