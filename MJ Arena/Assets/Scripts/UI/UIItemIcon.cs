using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    /// <summary>
    /// One cosmetic item drawn as a small icon (CUSTOMIZE grid, category row): clothes on a faint stickman, zoomed
    /// onto the piece; every other slot as a little neon drawing in the style's colour (bolt, soap, shield ring...).
    /// One UI mesh, redrawn only when the item changes - hundreds of these are cheap.
    /// </summary>
    public class UIItemIcon : MaskableGraphic
    {
        CosmeticSlot slot;
        int style = -1;
        bool dim;
        readonly StrokeList strokes = new StrokeList();
        Rect clip;   // nothing is drawn outside the icon's own rect (the body runs past a zoomed-in hat)
        static readonly Color BodyColor = new Color(0.55f, 0.62f, 0.8f, 0.55f);

        public void Set(CosmeticSlot s, int st, bool dimmed)
        {
            if (s == slot && st == style && dimmed == dim) return;
            slot = s; style = st; dim = dimmed;
            SetVerticesDirty();
        }

        static bool IsClothes(CosmeticSlot s)
        {
            return s == CosmeticSlot.Head || s == CosmeticSlot.Top || s == CosmeticSlot.Pants || s == CosmeticSlot.Gloves || s == CosmeticSlot.Shoes;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (style < 0) return;
            strokes.Clear();
            int bodyStrokes = 0;
            Rect focus;
            if (IsClothes(slot) || slot == CosmeticSlot.Ready)
            {
                var pose = slot == CosmeticSlot.Ready ? UIStickman.ReadyPose(Cosmetics.SecretSet.None, style, 0.35f, 0f) : StickPose.Standing();
                var look = Look.Classic;
                if (slot != CosmeticSlot.Ready) look[slot] = style;
                // the outfit piece first (its size decides the zoom), then the body under it
                OutfitShapes.Draw(strokes, look, pose, 0f, false);
                int outfit = strokes.strokes.Count;
                focus = outfit > 0 && slot != CosmeticSlot.Ready ? Bounds(0, outfit) : DefaultFocus(slot, pose);
                bodyStrokes = AddBody(pose, !OutfitShapes.HidesLegs(look), slot == CosmeticSlot.Ready ? Color.white : BodyColor);
            }
            else
            {
                Glyph(Cosmetics.ColorOf(slot, style));
                focus = strokes.strokes.Count > 0 ? Bounds(0, strokes.strokes.Count) : new Rect(-1f, -1f, 2f, 2f);
            }

            // fit the focus box into the rect (a little margin, never zoom so far that a glove fills the tile)
            var r = rectTransform.rect;
            clip = r;
            float minSize = slot == CosmeticSlot.Gloves || slot == CosmeticSlot.Shoes ? 0.55f : 0.7f;
            if (!IsClothes(slot)) minSize = 0.5f;
            float w = Mathf.Max(focus.width, minSize), h = Mathf.Max(focus.height, minSize);
            float k = Mathf.Min(r.width * 0.86f / w, r.height * 0.86f / h);
            Vector2 o = r.center - focus.center * k;
            float a = dim ? 0.45f : 1f;

            // body strokes (added last) are drawn first, under the outfit
            int n = strokes.strokes.Count;
            for (int i = n - bodyStrokes; i < n; i++) AddStroke(vh, strokes.strokes[i], o, k, a);
            for (int layer = -3; layer <= 2; layer++)
                for (int i = 0; i < n - bodyStrokes; i++)
                    if (strokes.strokes[i].layer == layer || (layer == 2 && (strokes.strokes[i].layer > 2 || strokes.strokes[i].layer < -3)))
                        AddStroke(vh, strokes.strokes[i], o, k, a);
        }

        Rect Bounds(int from, int to)
        {
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            for (int i = from; i < to; i++)
            {
                var s = strokes.strokes[i];
                for (int j = 0; j < s.count; j++)
                {
                    var p = strokes.points[s.start + j];
                    x0 = Mathf.Min(x0, p.x); y0 = Mathf.Min(y0, p.y); x1 = Mathf.Max(x1, p.x); y1 = Mathf.Max(y1, p.y);
                }
            }
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        static Rect DefaultFocus(CosmeticSlot s, StickPose p)
        {
            switch (s)
            {
                case CosmeticSlot.Head: return new Rect(p.head.x - 0.3f, p.head.y - 0.3f, 0.6f, 0.6f);
                case CosmeticSlot.Top: return Rect.MinMaxRect(p.hip.x - 0.35f, p.hip.y, p.neck.x + 0.35f, p.neck.y + 0.1f);
                case CosmeticSlot.Pants: return Rect.MinMaxRect(p.hip.x - 0.35f, Mathf.Min(p.footB.y, p.footF.y), p.hip.x + 0.35f, p.hip.y + 0.1f);
                case CosmeticSlot.Gloves: return Rect.MinMaxRect(Mathf.Min(p.handB.x, p.handF.x) - 0.1f, Mathf.Min(p.handB.y, p.handF.y) - 0.15f, Mathf.Max(p.handB.x, p.handF.x) + 0.1f, p.shoulder.y);
                case CosmeticSlot.Shoes: return Rect.MinMaxRect(Mathf.Min(p.footB.x, p.footF.x) - 0.2f, Mathf.Min(p.footB.y, p.footF.y) - 0.1f, Mathf.Max(p.footB.x, p.footF.x) + 0.2f, p.kneeF.y);
                default: return new Rect(-0.6f, -1f, 1.2f, 2.1f);   // the whole stickman (READY)
            }
        }

        int AddBody(StickPose p, bool legs, Color c)
        {
            int before = strokes.strokes.Count;
            const float bw = 0.09f;
            Seg(c, bw, p.hip, p.neck);
            if (legs)
            {
                Seg(c, bw, p.hip, p.kneeB); Seg(c, bw, p.kneeB, p.footB);
                Seg(c, bw, p.hip, p.kneeF); Seg(c, bw, p.kneeF, p.footF);
            }
            Seg(c, bw, p.shoulder, p.elbowB); Seg(c, bw, p.elbowB, p.handB);
            Seg(c, bw, p.shoulder, p.elbowF); Seg(c, bw, p.elbowF, p.handF);
            strokes.Begin(c, bw, 0, true);
            for (int i = 0; i < 14; i++)
            {
                float a = i * Mathf.PI * 2f / 14f;
                strokes.Add(p.head + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * StickmanVisual.HeadR);
            }
            strokes.End();
            return strokes.strokes.Count - before;
        }

        void Seg(Color c, float w, Vector2 a, Vector2 b) { strokes.Begin(c, w); strokes.Add(a); strokes.Add(b); strokes.End(); }

        void Poly(Color c, float w, bool loop, params Vector2[] pts)
        {
            strokes.Begin(c, w, 0, loop);
            for (int i = 0; i < pts.Length; i++) strokes.Add(pts[i]);
            strokes.End();
        }

        void Circle(Color c, float w, Vector2 at, float r, int n = 16)
        {
            strokes.Begin(c, w, 0, true);
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                strokes.Add(at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
            }
            strokes.End();
        }

        static Vector2 V(float x, float y) { return new Vector2(x, y); }

        /// <summary>Liang-Barsky: cuts the segment to the rect; false when it lies fully outside.</summary>
        static bool ClipToRect(ref Vector2 a, ref Vector2 b, Rect r)
        {
            float t0 = 0f, t1 = 1f;
            Vector2 d = b - a;
            float[] p = { -d.x, d.x, -d.y, d.y };
            float[] q = { a.x - r.xMin, r.xMax - a.x, a.y - r.yMin, r.yMax - a.y };
            for (int i = 0; i < 4; i++)
            {
                if (Mathf.Abs(p[i]) < 1e-6f) { if (q[i] < 0f) return false; continue; }
                float t = q[i] / p[i];
                if (p[i] < 0f) { if (t > t1) return false; if (t > t0) t0 = t; }
                else { if (t < t0) return false; if (t < t1) t1 = t; }
            }
            Vector2 a0 = a;
            a = a0 + d * t0;
            b = a0 + d * t1;
            return true;
        }

        /// <summary>A small drawing of the slot in the style's colour (unit box -1..1).</summary>
        void Glyph(Color c)
        {
            var soft = new Color(c.r, c.g, c.b, 0.45f);
            const float w = 0.13f;
            switch (slot)
            {
                case CosmeticSlot.Trail:
                    if (style == 0) { Poly(soft, w, false, V(-0.6f, 0f), V(0.6f, 0f)); break; }
                    for (int i = 0; i < 3; i++)
                    {
                        float y = 0.45f - i * 0.45f, len = 1.6f - i * 0.3f;
                        strokes.Begin(new Color(c.r, c.g, c.b, 1f - i * 0.25f), w);
                        for (int j = 0; j <= 8; j++)
                        {
                            float t = j / 8f;
                            strokes.Add(V(0.8f - len * t, y + Mathf.Sin(t * Mathf.PI * 2f + i) * 0.04f * (style % 3 + 1)));
                        }
                        strokes.End();
                    }
                    break;
                case CosmeticSlot.Shield:
                {
                    bool loop;
                    var pts = OutfitShapes.ShieldShape(style, Vector2.zero, 0.85f, 0.3f, out loop);
                    strokes.Begin(c, w, 0, loop);
                    for (int i = 0; i < pts.Length; i++) strokes.Add(pts[i]);
                    strokes.End();
                    Circle(soft, 0.06f, Vector2.zero, 0.25f, 10);
                    break;
                }
                case CosmeticSlot.Lightning:
                    Poly(c, w, false, V(0.15f, 1f), V(-0.35f, 0.05f), V(0.1f, 0.05f), V(-0.2f, -1f));
                    Poly(soft, 0.07f, false, V(0.45f, 0.5f), V(0.25f, 0.1f), V(0.45f, 0.1f), V(0.3f, -0.3f));
                    break;
                case CosmeticSlot.Soap:
                    Poly(c, w, true, V(-0.8f, -0.35f), V(0.8f, -0.35f), V(0.95f, -0.15f), V(0.95f, 0.15f), V(0.8f, 0.35f), V(-0.8f, 0.35f), V(-0.95f, 0.15f), V(-0.95f, -0.15f));
                    Circle(soft, 0.07f, V(-0.35f, 0.75f), 0.18f, 10);
                    Circle(soft, 0.07f, V(0.3f, 0.9f), 0.12f, 10);
                    break;
                case CosmeticSlot.Freeze:
                    Poly(c, w, true, V(-0.75f, -0.75f), V(0.75f, -0.75f), V(0.75f, 0.75f), V(-0.75f, 0.75f));
                    Poly(soft, 0.08f, false, V(-0.45f, 0.15f), V(-0.15f, 0.45f));
                    Poly(soft, 0.08f, false, V(-0.45f, -0.2f), V(0.2f, 0.45f));
                    break;
                case CosmeticSlot.Teleport:
                {
                    strokes.Begin(c, w);
                    for (int i = 0; i <= 40; i++)
                    {
                        float t = i / 40f, a = t * Mathf.PI * 4.5f;
                        strokes.Add(V(Mathf.Cos(a), Mathf.Sin(a)) * (0.1f + t * 0.85f));
                    }
                    strokes.End();
                    break;
                }
                case CosmeticSlot.Fog:
                    for (int i = 0; i < 3; i++)
                    {
                        strokes.Begin(i == 1 ? c : soft, w);
                        for (int j = 0; j <= 12; j++)
                        {
                            float t = j / 12f;
                            strokes.Add(V(-0.9f + t * 1.8f, 0.5f - i * 0.5f + Mathf.Sin(t * Mathf.PI * 3f + i) * 0.12f));
                        }
                        strokes.End();
                    }
                    break;
                case CosmeticSlot.DoubleJump:
                    Poly(c, w, false, V(-0.6f, -0.1f), V(0f, 0.5f), V(0.6f, -0.1f));
                    Poly(soft, w, false, V(-0.6f, -0.6f), V(0f, 0f), V(0.6f, -0.6f));
                    break;
                case CosmeticSlot.SecondLife:
                {
                    strokes.Begin(c, w, 0, true);
                    for (int i = 0; i < 32; i++)
                    {
                        float t = i / 32f * Mathf.PI * 2f;
                        float x = 16f * Mathf.Pow(Mathf.Sin(t), 3f);
                        float y = 13f * Mathf.Cos(t) - 5f * Mathf.Cos(2f * t) - 2f * Mathf.Cos(3f * t) - Mathf.Cos(4f * t);
                        strokes.Add(V(x, y) / 17f);
                    }
                    strokes.End();
                    break;
                }
                case CosmeticSlot.Boxes:
                    Poly(c, w, true, V(-0.75f, -0.75f), V(0.75f, -0.75f), V(0.75f, 0.75f), V(-0.75f, 0.75f));
                    Poly(c, 0.1f, false, V(-0.22f, 0.2f), V(-0.12f, 0.38f), V(0.12f, 0.4f), V(0.24f, 0.22f), V(0.05f, 0.02f), V(0f, -0.15f));
                    Poly(c, 0.1f, false, V(0f, -0.35f), V(0f, -0.45f));
                    break;
                case CosmeticSlot.Go:
                    Poly(soft, w, false, V(-0.6f, -1f), V(-0.6f, 0.9f));
                    Poly(c, w, true, V(-0.6f, 0.9f), V(0.8f, 0.6f), V(-0.6f, 0.2f));
                    break;
                case CosmeticSlot.Obstacles:
                    Poly(c, w, false, V(-1f, -0.5f), V(-0.67f, 0.4f), V(-0.33f, -0.5f), V(0f, 0.4f), V(0.33f, -0.5f), V(0.67f, 0.4f), V(1f, -0.5f));
                    Poly(soft, w, false, V(-1f, -0.7f), V(1f, -0.7f));
                    break;
                case CosmeticSlot.Doors:
                    Poly(c, w, true, V(-0.6f, -1f), V(0.3f, -1f), V(0.3f, 0.9f), V(-0.6f, 0.9f));
                    Circle(soft, 0.08f, V(0.7f, -0.2f), 0.15f, 10);
                    break;
                default:
                    Circle(c, w, Vector2.zero, 0.7f);
                    break;
            }
        }

        void AddStroke(VertexHelper vh, StrokeList.Stroke s, Vector2 o, float k, float alpha)
        {
            var pts = strokes.points;
            var c = s.color; c.a *= alpha;
            for (int i = 0; i + 1 < s.count; i++) Line(vh, o, k, c, s.width, pts[s.start + i], pts[s.start + i + 1]);
            if (s.loop && s.count > 2) Line(vh, o, k, c, s.width, pts[s.start + s.count - 1], pts[s.start]);
        }

        void Line(VertexHelper vh, Vector2 o, float k, Color c, float width, Vector2 a, Vector2 b)
        {
            Vector2 pa = o + a * k, pb = o + b * k;
            if (!ClipToRect(ref pa, ref pb, clip)) return;
            Vector2 d = pb - pa;
            float len = d.magnitude;
            if (len < 1e-4f) return;
            d /= len;
            float hw = Mathf.Clamp(width * k * 0.5f, 0.6f, 2.2f);
            Vector2 n = new Vector2(-d.y, d.x) * hw;
            pa -= d * hw * 0.6f; pb += d * hw * 0.6f;
            int start = vh.currentVertCount;
            Color32 col = c;
            vh.AddVert(pa + n, col, Vector4.zero);
            vh.AddVert(pb + n, col, Vector4.zero);
            vh.AddVert(pb - n, col, Vector4.zero);
            vh.AddVert(pa - n, col, Vector4.zero);
            vh.AddTriangle(start, start + 1, start + 2);
            vh.AddTriangle(start, start + 2, start + 3);
        }
    }
}
