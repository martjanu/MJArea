using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    /// <summary>
    /// A standing stickman in its outfit, drawn as one UI mesh (the room's player cards). Uses the same
    /// shapes as the runners in the world, plus a short streak behind for the trail.
    /// </summary>
    public class UIStickman : MaskableGraphic
    {
        Color body = Color.white;
        Look look;
        bool built;
        readonly StrokeList strokes = new StrokeList();
        StickPose pose = StickPose.Standing();
        const float BodyWidth = 0.09f;

        /// <summary>Moves while waiting (breathes, waves, stretches); dances when `Ready`.</summary>
        public bool animate = true;
        public bool Ready;
        float age;
        float seed;

        protected override void Awake()
        {
            base.Awake();
            seed = Random.Range(0f, 10f);   // each card out of step with the others
        }

        void Update()
        {
            if (!animate) return;
            age += Time.unscaledDeltaTime;
            pose = StickPose.Waiting(age, seed, Ready);
            SetVerticesDirty();
        }

        /// <summary>Redraws only when something changed (called every frame by the room screen).</summary>
        public void Set(Color bodyColor, Look newLook)
        {
            if (built && bodyColor == body && newLook.code == look.code) return;
            built = true;
            body = bodyColor;
            look = newLook;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            // the stickman spans about -0.95..0.9 m; leave room above for tall hats
            float k = r.height / 2.3f;
            Vector2 origin = r.center + new Vector2(0f, -0.15f * k);

            strokes.Clear();
            int trail = look[CosmeticSlot.Trail];
            if (trail != 0)
            {
                // the trail: a fading streak behind the hips
                Color tc = Cosmetics.ColorOf(CosmeticSlot.Trail, trail);
                for (int i = 0; i < 3; i++)
                {
                    strokes.Begin(new Color(tc.r, tc.g, tc.b, 0.8f - i * 0.25f), 0.1f, -3);
                    strokes.Add(new Vector2(-0.12f - i * 0.18f, 0f));
                    strokes.Add(new Vector2(-0.3f - i * 0.18f, 0f));
                    strokes.End();
                }
            }
            OutfitShapes.Draw(strokes, look, pose, age, animate);

            // the body first, then the outfit on top in layer order
            AddBody(vh, origin, k);
            for (int layer = -3; layer <= 2; layer++)
                for (int i = 0; i < strokes.strokes.Count; i++)
                    if (strokes.strokes[i].layer == layer) AddStroke(vh, strokes.strokes[i], origin, k);
        }

        void AddBody(VertexHelper vh, Vector2 o, float k)
        {
            var p = pose;
            Line(vh, o, k, body, BodyWidth, p.hip, p.neck);
            if (!OutfitShapes.HidesLegs(look))   // a Dark Mage robe covers the legs
            {
                Line(vh, o, k, body, BodyWidth, p.hip, p.kneeB); Line(vh, o, k, body, BodyWidth, p.kneeB, p.footB);
                Line(vh, o, k, body, BodyWidth, p.hip, p.kneeF); Line(vh, o, k, body, BodyWidth, p.kneeF, p.footF);
            }
            Line(vh, o, k, body, BodyWidth, p.shoulder, p.elbowB); Line(vh, o, k, body, BodyWidth, p.elbowB, p.handB);
            Line(vh, o, k, body, BodyWidth, p.shoulder, p.elbowF); Line(vh, o, k, body, BodyWidth, p.elbowF, p.handF);
            const int n = 14;
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                Line(vh, o, k, body, BodyWidth, p.head + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * StickmanVisual.HeadR,
                     p.head + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * StickmanVisual.HeadR);
            }
        }

        void AddStroke(VertexHelper vh, StrokeList.Stroke s, Vector2 o, float k)
        {
            var pts = strokes.points;
            for (int i = 0; i + 1 < s.count; i++) Line(vh, o, k, s.color, s.width, pts[s.start + i], pts[s.start + i + 1]);
            if (s.loop && s.count > 2) Line(vh, o, k, s.color, s.width, pts[s.start + s.count - 1], pts[s.start]);
        }

        /// <summary>A thick segment as one quad, a little longer at both ends so joints meet.</summary>
        static void Line(VertexHelper vh, Vector2 o, float k, Color c, float width, Vector2 a, Vector2 b)
        {
            Vector2 pa = o + a * k, pb = o + b * k;
            Vector2 d = pb - pa;
            float len = d.magnitude;
            if (len < 1e-4f) return;
            d /= len;
            float hw = Mathf.Max(0.6f, width * k * 0.5f);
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
