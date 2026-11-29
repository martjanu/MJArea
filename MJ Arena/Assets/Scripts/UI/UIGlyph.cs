using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    /// <summary>
    /// A small neon line drawing for an achievement tile (SHOP): trophy, road with a flag, mystery box, lightning bolt,
    /// soap. Drawn in a unit box (-1..1) scaled into the rect; one UI mesh, redrawn only when the kind or colour changes.
    /// </summary>
    public class UIGlyph : MaskableGraphic
    {
        Economy.AchievementIcon kind;
        Color tint = Color.white;
        bool set;
        readonly List<Vector2[]> lines = new List<Vector2[]>();
        readonly List<float> widths = new List<float>();
        readonly List<float> alphas = new List<float>();

        public void Set(Economy.AchievementIcon k, Color c)
        {
            if (set && k == kind && c == tint) return;
            set = true; kind = k; tint = c;
            SetVerticesDirty();
        }

        static Vector2 V(float x, float y) { return new Vector2(x, y); }

        void Add(float w, float a, bool loop, params Vector2[] pts)
        {
            if (loop) { var p = new Vector2[pts.Length + 1]; pts.CopyTo(p, 0); p[pts.Length] = pts[0]; pts = p; }
            lines.Add(pts); widths.Add(w); alphas.Add(a);
        }

        void Circle(float w, float a, Vector2 c, float r, int n)
        {
            var p = new Vector2[n];
            for (int i = 0; i < n; i++) { float t = i * Mathf.PI * 2f / n; p[i] = c + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * r; }
            Add(w, a, true, p);
        }

        void Build()
        {
            lines.Clear(); widths.Clear(); alphas.Clear();
            const float w = 0.13f, thin = 0.08f;
            switch (kind)
            {
                case Economy.AchievementIcon.Trophy:
                    // the cup, its two handles, the stem and the base
                    Add(w, 1f, false, V(-0.55f, 0.85f), V(-0.5f, 0.2f), V(-0.3f, -0.1f), V(0f, -0.2f), V(0.3f, -0.1f), V(0.5f, 0.2f), V(0.55f, 0.85f));
                    Add(w, 1f, false, V(-0.6f, 0.85f), V(0.6f, 0.85f));
                    Add(thin, 0.7f, false, V(-0.52f, 0.7f), V(-0.85f, 0.65f), V(-0.8f, 0.3f), V(-0.45f, 0.2f));
                    Add(thin, 0.7f, false, V(0.52f, 0.7f), V(0.85f, 0.65f), V(0.8f, 0.3f), V(0.45f, 0.2f));
                    Add(w, 1f, false, V(0f, -0.2f), V(0f, -0.6f));
                    Add(w, 1f, false, V(-0.45f, -0.85f), V(0.45f, -0.85f), V(0.3f, -0.6f), V(-0.3f, -0.6f), V(-0.45f, -0.85f));
                    Add(thin, 0.6f, false, V(-0.05f, 0.6f), V(0.1f, 0.4f));   // a glint
                    break;
                case Economy.AchievementIcon.Road:
                    // a road running into the distance and a finish flag on a pole
                    Add(w, 1f, false, V(-0.9f, -0.9f), V(-0.2f, 0.3f));
                    Add(w, 1f, false, V(0.5f, -0.9f), V(0.05f, 0.3f));
                    Add(thin, 0.6f, false, V(-0.2f, -0.85f), V(-0.15f, -0.6f));
                    Add(thin, 0.6f, false, V(-0.12f, -0.35f), V(-0.09f, -0.15f));
                    Add(thin, 0.6f, false, V(-0.06f, 0.02f), V(-0.05f, 0.15f));
                    Add(w, 1f, false, V(0.45f, 0.1f), V(0.45f, 0.95f));
                    Add(w, 1f, true, V(0.45f, 0.95f), V(0.95f, 0.8f), V(0.45f, 0.6f));
                    break;
                case Economy.AchievementIcon.Box:
                    // a mystery box with its question mark
                    Add(w, 1f, true, V(-0.75f, -0.75f), V(0.75f, -0.75f), V(0.75f, 0.75f), V(-0.75f, 0.75f));
                    Add(0.1f, 1f, false, V(-0.22f, 0.2f), V(-0.12f, 0.38f), V(0.12f, 0.4f), V(0.24f, 0.22f), V(0.05f, 0.02f), V(0f, -0.15f));
                    Add(0.1f, 1f, false, V(0f, -0.35f), V(0f, -0.45f));
                    break;
                case Economy.AchievementIcon.Bolt:
                    Add(w, 1f, false, V(0.25f, 1f), V(-0.35f, 0.05f), V(0.1f, 0.05f), V(-0.25f, -1f));
                    Add(thin, 0.5f, false, V(0.55f, 0.5f), V(0.35f, 0.1f), V(0.55f, 0.1f), V(0.4f, -0.3f));
                    break;
                default:   // Soap: the bar and a couple of bubbles
                    Add(w, 1f, true, V(-0.8f, -0.55f), V(0.8f, -0.55f), V(0.95f, -0.35f), V(0.95f, -0.05f), V(0.8f, 0.15f), V(-0.8f, 0.15f), V(-0.95f, -0.05f), V(-0.95f, -0.35f));
                    Circle(thin, 0.6f, V(-0.3f, 0.55f), 0.2f, 12);
                    Circle(thin, 0.6f, V(0.35f, 0.75f), 0.14f, 10);
                    break;
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (!set) return;
            Build();
            var r = rectTransform.rect;
            float k = Mathf.Min(r.width, r.height) * 0.5f * 0.86f;
            Vector2 o = r.center;
            for (int i = 0; i < lines.Count; i++)
            {
                var c = tint; c.a *= alphas[i];
                var p = lines[i];
                for (int j = 0; j + 1 < p.Length; j++) Line(vh, o + p[j] * k, o + p[j + 1] * k, Mathf.Clamp(widths[i] * k * 0.5f, 0.7f, 2.4f), c);
            }
        }

        static void Line(VertexHelper vh, Vector2 a, Vector2 b, float hw, Color c)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 1e-4f) return;
            d /= len;
            Vector2 n = new Vector2(-d.y, d.x) * hw;
            a -= d * hw * 0.6f; b += d * hw * 0.6f;
            int start = vh.currentVertCount;
            Color32 col = c;
            vh.AddVert(a + n, col, Vector4.zero);
            vh.AddVert(b + n, col, Vector4.zero);
            vh.AddVert(b - n, col, Vector4.zero);
            vh.AddVert(a - n, col, Vector4.zero);
            vh.AddTriangle(start, start + 1, start + 2);
            vh.AddTriangle(start, start + 2, start + 3);
        }
    }
}
