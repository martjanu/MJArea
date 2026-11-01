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
            var set = Ready ? Cosmetics.SecretSet.None : Cosmetics.FullSet(look);
            if (set == Cosmetics.SecretSet.DarkMage) pose = MageReading(age + seed);
            else if (set == Cosmetics.SecretSet.Spartan) pose = SpartanGuard(age + seed);
            else pose = StickPose.Waiting(age, seed, Ready);
            SetVerticesDirty();
        }

        // A unique set worn in full has its own waiting: DARK MAGE reads his spell book (pages flip, glowing
        // rune-letters rise out of it and fade), SPARTAN stands guard behind his shield, spear up, a glint on the tip.
        const float PageEvery = 2.6f, GlintEvery = 3.2f;

        static StickPose MageReading(float t)
        {
            float nod = Mathf.Sin(t * 1.1f) * 0.02f;
            return StickPose.Make(new Vector2(0f, StickmanVisual.HipY), new Vector2(0.04f + nod, StickmanVisual.NeckY - 0.02f),
                0.1f, 0f, -0.1f, 0f, 0.75f, 1.35f, 0.55f, 1.55f);
        }

        static StickPose SpartanGuard(float t)
        {
            float breathe = Mathf.Sin(t * 1.6f) * 0.015f;
            var hip = new Vector2(-0.03f, StickmanVisual.HipY - 0.12f);
            return StickPose.Make(hip, hip + new Vector2(0.12f, 0.5f + breathe),
                0.55f, 0.75f, -0.3f, 0.45f, 0.25f, 1.25f, 1.25f, 0.35f);
        }

        // little rune glyphs (strokes in a 1 x 1 box) that rise out of the book
        static readonly Vector2[][] Runes =
        {
            new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0.6f, 0.7f), new Vector2(0f, 0.45f) },
            new[] { new Vector2(0f, 0f), new Vector2(0.5f, 1f), new Vector2(1f, 0f) },
            new[] { new Vector2(0f, 1f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(1f, 1f) },
            new[] { new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, 0.6f), new Vector2(1f, 0.6f) },
            new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0.4f), new Vector2(0.3f, 0.4f) },
        };

        /// <summary>The unique sets' extras on top: the Dark Mage's book and runes, the glint on the Spartan's spear.</summary>
        void UniqueExtras()
        {
            if (Ready) return;
            var set = Cosmetics.FullSet(look);
            float t = age + seed;
            if (set == Cosmetics.SecretSet.DarkMage)
            {
                // the open book held in both hands
                Vector2 spine = (pose.handF + pose.handB) * 0.5f + new Vector2(0.02f, 0.02f);
                Color db = Cosmetics.DarkBlue, dl = Cosmetics.DarkLight;
                strokes.Begin(db, 0.07f, 1);
                strokes.Add(spine + new Vector2(-0.22f, 0.06f)); strokes.Add(spine); strokes.Add(spine + new Vector2(0.22f, 0.06f));
                strokes.End();
                strokes.Begin(dl, 0.03f, 2);
                strokes.Add(spine + new Vector2(-0.2f, 0.1f)); strokes.Add(spine + new Vector2(0f, 0.04f)); strokes.Add(spine + new Vector2(0.2f, 0.1f));
                strokes.End();
                // now and then a page flips over from right to left
                float flip = Mathf.Repeat(t, PageEvery) / 0.35f;
                if (flip < 1f)
                {
                    float x = Mathf.Cos(flip * Mathf.PI) * 0.2f;
                    strokes.Begin(dl, 0.03f, 2);
                    strokes.Add(spine + new Vector2(0f, 0.04f)); strokes.Add(spine + new Vector2(x, 0.1f + Mathf.Sin(flip * Mathf.PI) * 0.12f));
                    strokes.End();
                }
                // magic words: rune-letters rising out of the pages, turning a little, fading out
                for (int k = 0; k < 4; k++)
                {
                    float life = 2.4f, ph = Mathf.Repeat(t + k * life / 4f, life) / life;
                    int glyph = (Mathf.FloorToInt((t + k * life / 4f) / life) * 3 + k) % Runes.Length;
                    float size = 0.1f, a = Mathf.Sin(ph * Mathf.PI);
                    Vector2 c = spine + new Vector2(Mathf.Sin(ph * 5f + k * 2f) * 0.12f + (k - 1.5f) * 0.06f, 0.15f + ph * 0.75f);
                    float rot = Mathf.Sin(ph * 4f + k) * 0.4f, cs = Mathf.Cos(rot), sn = Mathf.Sin(rot);
                    strokes.Begin(new Color(dl.r, dl.g, dl.b, a), 0.03f, 2);
                    foreach (var g in Runes[glyph])
                    {
                        var q = (g - new Vector2(0.5f, 0.5f)) * size;
                        strokes.Add(c + new Vector2(q.x * cs - q.y * sn, q.x * sn + q.y * cs));
                    }
                    strokes.End();
                }
            }
            else if (set == Cosmetics.SecretSet.Spartan)
            {
                // a short glint running up the spear tip every few seconds
                float g = Mathf.Repeat(t, GlintEvery) / 0.3f;
                if (g >= 1f) return;
                Vector2 tip = pose.handF + new Vector2(0f, 1.05f);
                float r = 0.04f + Mathf.Sin(g * Mathf.PI) * 0.09f;
                var hot = new Color(Cosmetics.HotGold.r, Cosmetics.HotGold.g, Cosmetics.HotGold.b, Mathf.Sin(g * Mathf.PI));
                strokes.Begin(hot, 0.025f, 2); strokes.Add(tip + new Vector2(-r, 0f)); strokes.Add(tip + new Vector2(r, 0f)); strokes.End();
                strokes.Begin(hot, 0.025f, 2); strokes.Add(tip + new Vector2(0f, -r)); strokes.Add(tip + new Vector2(0f, r)); strokes.End();
            }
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
            if (animate) UniqueExtras();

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
