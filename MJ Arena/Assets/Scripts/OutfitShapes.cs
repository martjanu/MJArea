using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// What every outfit style looks like: neon polylines placed on the stickman's joints. Shared by the
    /// runners in the world (StickmanOutfit) and the little stickmen on the room's player cards (UIStickman).
    /// Layers: -2 behind everything (cape, hood), -1 on the back arm / leg, 0 on the body, 1 on the front
    /// arm / leg, 2 on the head.
    /// </summary>
    public static class OutfitShapes
    {
        struct Frame
        {
            public Vector2 o, x, y;
            public Vector2 P(float a, float b) { return o + x * a + y * b; }
        }

        /// <summary>x = forward, y = `up`.</summary>
        static Frame Upright(Vector2 origin, Vector2 up)
        {
            up = up.sqrMagnitude > 1e-6f ? up.normalized : Vector2.up;
            return new Frame { o = origin, y = up, x = new Vector2(up.y, -up.x) };
        }

        /// <summary>x = along `dir`, y = to its left.</summary>
        static Frame Along(Vector2 origin, Vector2 dir)
        {
            dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector2.right;
            return new Frame { o = origin, x = dir, y = new Vector2(-dir.y, dir.x) };
        }

        static void Poly(StrokeList s, Frame f, Color c, float w, int layer, bool loop, float[] xy, float scale = 1f)
        {
            s.Begin(c, w, layer, loop);
            for (int i = 0; i + 1 < xy.Length; i += 2) s.Add(f.P(xy[i] * scale, xy[i + 1] * scale));
            s.End();
        }

        static void Seg(StrokeList s, Color c, float w, int layer, Vector2 a, Vector2 b)
        {
            s.Begin(c, w, layer);
            s.Add(a); s.Add(b);
            s.End();
        }

        /// <summary>Arc points around the frame's origin; 0° = forward, 90° = up.</summary>
        static void Arc(StrokeList s, Frame f, float r, float a0, float a1, int n)
        {
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.Lerp(a0, a1, i / (float)n) * Mathf.Deg2Rad;
                s.Add(f.P(Mathf.Cos(a) * r, Mathf.Sin(a) * r));
            }
        }

        static void Circle(StrokeList s, Vector2 c, float r, Color col, float w, int layer, int n = 10, float squash = 1f)
        {
            s.Begin(col, w, layer, true);
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                s.Add(c + new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r * squash));
            }
            s.End();
        }

        static void Star(StrokeList s, Vector2 c, float r, Color col, float w, int layer)
        {
            s.Begin(col, w, layer, true);
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
                float rr = i % 2 == 0 ? r : r * 0.45f;
                s.Add(c + new Vector2(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr));
            }
            s.End();
        }

        /// <summary>Points along a two-part limb: t = 0 at the root, 0.5 at the joint, 1 at the end.</summary>
        static void LimbPath(StrokeList s, Vector2 root, Vector2 mid, Vector2 end, float t0, float t1)
        {
            s.Add(LimbAt(root, mid, end, t0));
            if (t0 < 0.5f && t1 > 0.5f) s.Add(mid);
            s.Add(LimbAt(root, mid, end, t1));
        }

        static Vector2 LimbAt(Vector2 root, Vector2 mid, Vector2 end, float t)
        {
            return t <= 0.5f ? Vector2.Lerp(root, mid, t * 2f) : Vector2.Lerp(mid, end, (t - 0.5f) * 2f);
        }

        // ---------- DARK MAGE: a dark-blue body with a light-blue glowing edge ----------

        static readonly List<Vector2> dm = new List<Vector2>(32);

        /// <summary>The points collected in `dm`, drawn twice: a wide dark-blue body, then a thin light-blue edge on it.</summary>
        static void DarkStroke(StrokeList s, int layer, bool loop, float width = 0.11f)
        {
            s.Begin(Cosmetics.DarkBlue, width, layer, loop);
            for (int i = 0; i < dm.Count; i++) s.Add(dm[i]);
            s.End();
            s.Begin(Cosmetics.DarkLight, width * 0.32f, layer, loop);
            for (int i = 0; i < dm.Count; i++) s.Add(dm[i]);
            s.End();
            dm.Clear();
        }

        static void DarkPoly(StrokeList s, Frame f, int layer, bool loop, float[] xy, float width = 0.11f)
        {
            for (int i = 0; i + 1 < xy.Length; i += 2) dm.Add(f.P(xy[i], xy[i + 1]));
            DarkStroke(s, layer, loop, width);
        }

        static readonly float[] MageBrim = { -0.44f, 0.12f, 0.44f, 0.12f };
        static readonly float[] MageCone = { -0.22f, 0.12f, -0.12f, 0.55f, -0.38f, 0.86f, -0.02f, 0.62f, 0.22f, 0.12f };
        static readonly float[] MageBoot = { -0.06f, -0.035f, 0.18f, -0.035f, 0.26f, 0.05f, 0.21f, 0.1f, 0.17f, 0.06f, 0.05f, 0.07f, 0.05f, 0.17f, -0.06f, 0.17f };

        // ---------- SPARTAN: red with a bright gold edge, bronze, white-hot gold glints ----------

        /// <summary>The points collected in `dm`, drawn as a wide body in `body` with a thin gold edge on it.</summary>
        static void GoldStroke(StrokeList s, Color body, int layer, bool loop, float width = 0.1f)
        {
            s.Begin(body, width, layer, loop);
            for (int i = 0; i < dm.Count; i++) s.Add(dm[i]);
            s.End();
            s.Begin(Cosmetics.SpartaGold, width * 0.3f, layer, loop);
            for (int i = 0; i < dm.Count; i++) s.Add(dm[i]);
            s.End();
            dm.Clear();
        }

        static readonly Color Slit = new Color(0.04f, 0.02f, 0.02f);

        /// <summary>A round aspis: red disc, gold rim, gold lambda.</summary>
        public static void Aspis(StrokeList s, Vector2 c, float r, int layer)
        {
            s.Begin(Cosmetics.SpartaRed, r, layer, true);   // a ring as wide as half the radius fills the disc
            for (int i = 0; i < 14; i++) { float a = i * Mathf.PI * 2f / 14f; s.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * 0.5f); }
            s.End();
            Circle(s, c, r, Cosmetics.SpartaGold, r * 0.18f, layer, 16);
            s.Begin(Cosmetics.SpartaGold, r * 0.14f, layer);
            s.Add(c + new Vector2(-r * 0.45f, -r * 0.45f)); s.Add(c + new Vector2(0f, r * 0.5f)); s.Add(c + new Vector2(r * 0.45f, -r * 0.45f));
            s.End();
        }

        /// <summary>The robe hides the legs (StickmanVisual.HideLegs).</summary>
        public static bool HidesLegs(Look look) { return Cosmetics.IsDarkMage(CosmeticSlot.Top, look[CosmeticSlot.Top]); }

        /// <summary>Everything for one outfit (trail and shield are drawn elsewhere). `animate` = flapping capes,
        /// flickering flames (off for the still player cards).</summary>
        public static void Draw(StrokeList s, Look look, StickPose p, float time, bool animate)
        {
            Top(s, look[CosmeticSlot.Top], p, time, animate);
            Pants(s, look[CosmeticSlot.Pants], p);
            Shoes(s, look[CosmeticSlot.Shoes], p, animate);
            Gloves(s, look[CosmeticSlot.Gloves], p, animate);
            Head(s, look[CosmeticSlot.Head], p, time, animate);
        }

        // =====================================================================
        // hair / hats
        // =====================================================================

        static readonly float[] TopHatCrown = { -0.16f, 0.14f, -0.16f, 0.52f, 0.16f, 0.52f, 0.16f, 0.14f };
        static readonly float[] CrownShape = { -0.18f, 0.12f, -0.18f, 0.32f, -0.09f, 0.22f, 0f, 0.36f, 0.09f, 0.22f, 0.18f, 0.32f, 0.18f, 0.12f };
        static readonly float[] CowboyBrim = { -0.42f, 0.16f, -0.3f, 0.11f, 0.3f, 0.11f, 0.42f, 0.16f };
        static readonly float[] CowboyCrown = { -0.18f, 0.11f, -0.15f, 0.38f, 0f, 0.31f, 0.15f, 0.38f, 0.18f, 0.11f };
        static readonly float[] WizardCone = { -0.18f, 0.13f, -0.1f, 0.42f, -0.3f, 0.66f, 0.02f, 0.46f, 0.18f, 0.13f };
        static readonly float[] HornBack = { -0.2f, 0.1f, -0.34f, 0.2f, -0.38f, 0.38f };
        static readonly float[] HornFront = { 0.2f, 0.1f, 0.34f, 0.2f, 0.38f, 0.38f };
        static readonly Color Horn = new Color(1f, 0.93f, 0.78f);
        static readonly Color HatBand = new Color(1f, 0.25f, 0.3f);

        static void Head(StrokeList s, int style, StickPose p, float time, bool animate)
        {
            if (style == 0) return;
            Color c = Cosmetics.ColorOf(CosmeticSlot.Head, style);
            var f = Upright(p.head, p.neck - p.hip);
            const float r = StickmanVisual.HeadR, w = 0.065f;
            if (Cosmetics.IsDarkMage(CosmeticSlot.Head, style))
            {
                // the big mage hat: wide brim, tall cone with a bent tip
                DarkPoly(s, f, 2, false, MageBrim, 0.1f);
                DarkPoly(s, f, 2, false, MageCone);
                return;
            }
            if (Cosmetics.IsSpartan(CosmeticSlot.Head, style))
            {
                // Corinthian helmet: bronze dome down to the cheek guards, a T-shaped opening
                dm.Add(f.P(-0.21f, -0.2f));
                for (int i = 0; i <= 10; i++) { float a = Mathf.Lerp(195f, 15f, i / 10f) * Mathf.Deg2Rad; dm.Add(f.P(Mathf.Cos(a) * (r + 0.045f), Mathf.Sin(a) * (r + 0.045f))); }
                dm.Add(f.P(0.23f, -0.02f)); dm.Add(f.P(0.2f, -0.22f));
                GoldStroke(s, Cosmetics.Bronze, 2, false, 0.09f);
                Seg(s, Slit, 0.05f, 2, f.P(0.02f, 0.04f), f.P(0.24f, 0.04f));
                Seg(s, Slit, 0.05f, 2, f.P(0.13f, 0.04f), f.P(0.13f, -0.2f));
                // a tall crest of red horsehair: strands from front to back, rippling in a wave
                for (int i = 0; i < 6; i++)
                {
                    float a = Mathf.Lerp(100f, 175f, i / 5f) * Mathf.Deg2Rad;
                    float wave = animate ? Mathf.Sin(time * 9f - i * 0.9f) * 0.05f : 0f;
                    Vector2 b = f.P(Mathf.Cos(a) * (r + 0.05f), Mathf.Sin(a) * (r + 0.05f));
                    dm.Add(b);
                    dm.Add(b + f.y * (0.16f + wave) + f.x * (-0.05f - i * 0.02f));
                    dm.Add(b + f.y * (0.12f - wave) + f.x * (-0.18f - i * 0.03f));
                    GoldStroke(s, Cosmetics.SpartaRed, 2, false, 0.06f);
                }
                return;
            }
            switch (style)
            {
                case 1:   // CAP: dome + visor
                    s.Begin(c, w, 2); s.Add(f.P(-0.2f, 0.05f)); Arc(s, f, r + 0.02f, 165f, 15f, 10); s.Add(f.P(0.2f, 0.05f)); s.End();
                    Seg(s, c, w, 2, f.P(0.12f, 0.07f), f.P(0.4f, 0.04f));
                    break;
                case 2:   // BEANIE: dome, band, pompom
                    s.Begin(c, w, 2); Arc(s, f, r + 0.035f, 180f, 0f, 12); s.End();
                    Seg(s, c, w, 2, f.P(-0.23f, 0.03f), f.P(0.23f, 0.03f));
                    Circle(s, f.P(0f, r + 0.1f), 0.05f, c, 0.05f, 2, 8);
                    break;
                case 3:   // TOP HAT
                    Seg(s, c, w, 2, f.P(-0.3f, 0.14f), f.P(0.3f, 0.14f));
                    Poly(s, f, c, w, 2, false, TopHatCrown);
                    Seg(s, HatBand, 0.05f, 2, f.P(-0.15f, 0.22f), f.P(0.15f, 0.22f));
                    break;
                case 4:   // SPIKES: a zig-zag over the top, back to front
                    s.Begin(c, 0.055f, 2);
                    for (int i = 0; i <= 12; i++)
                    {
                        float a = (170f - i * 12.5f) * Mathf.Deg2Rad, rr = i % 2 == 0 ? r + 0.02f : r + 0.15f;
                        s.Add(f.P(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr));
                    }
                    s.End();
                    break;
                case 5:   // MOHAWK: a tall crest, highest in the middle
                    s.Begin(c, 0.055f, 2);
                    for (int i = 0; i <= 10; i++)
                    {
                        float a = (150f - i * 10f) * Mathf.Deg2Rad;
                        float rr = i % 2 == 0 ? r + 0.01f : r + 0.1f + 0.12f * Mathf.Sin(i / 10f * Mathf.PI);
                        s.Add(f.P(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr));
                    }
                    s.End();
                    break;
                case 6:   // CROWN
                    Poly(s, f, c, w, 2, true, CrownShape);
                    break;
                case 7:   // HEADBAND with two tails flying behind
                {
                    Seg(s, c, 0.075f, 2, f.P(-0.2f, 0.08f), f.P(0.2f, 0.08f));
                    float wave = animate ? Mathf.Sin(time * 14f) * 0.04f : 0f;
                    s.Begin(c, 0.05f, 2); s.Add(f.P(-0.19f, 0.08f)); s.Add(f.P(-0.33f, 0.04f + wave)); s.Add(f.P(-0.47f, 0.01f - wave)); s.End();
                    s.Begin(c, 0.05f, 2); s.Add(f.P(-0.19f, 0.07f)); s.Add(f.P(-0.31f, -0.02f - wave)); s.Add(f.P(-0.42f, -0.07f + wave)); s.End();
                    break;
                }
                case 8:   // COWBOY
                    Poly(s, f, c, w, 2, false, CowboyBrim);
                    Poly(s, f, c, w, 2, false, CowboyCrown);
                    break;
                case 9:   // WIZARD: a bent cone with a star
                    Seg(s, c, w, 2, f.P(-0.32f, 0.13f), f.P(0.32f, 0.13f));
                    Poly(s, f, c, w, 2, false, WizardCone);
                    Star(s, f.P(0f, 0.26f), 0.06f, new Color(1f, 0.85f, 0.25f), 0.035f, 2);
                    break;
                default:  // VIKING: helmet and horns
                    s.Begin(c, w, 2); Arc(s, f, r + 0.035f, 180f, 0f, 12); s.End();
                    Seg(s, c, w, 2, f.P(-0.23f, 0.04f), f.P(0.23f, 0.04f));
                    Poly(s, f, Horn, 0.06f, 2, false, HornBack);
                    Poly(s, f, Horn, 0.06f, 2, false, HornFront);
                    break;
            }
        }

        // =====================================================================
        // tops
        // =====================================================================

        const float TorsoHalf = 0.12f;
        static readonly Color Tie = new Color(1f, 0.25f, 0.3f);
        static readonly Color Light = new Color(0.95f, 0.97f, 1f);

        static void TorsoOutline(StrokeList s, Frame f, Color c, float L, float bottom, float topK)
        {
            float hw = TorsoHalf;
            s.Begin(c, 0.06f, 0, true);
            s.Add(f.P(-hw, bottom)); s.Add(f.P(hw, bottom)); s.Add(f.P(hw * 1.1f, L * topK)); s.Add(f.P(-hw * 1.1f, L * topK));
            s.End();
        }

        /// <summary>Sleeves on both arms, `t` along the arm (0.5 = elbow, 0.9 = almost the hand).</summary>
        static void Sleeves(StrokeList s, StickPose p, Color c, float t, float w)
        {
            s.Begin(c, w, -1); LimbPath(s, p.shoulder, p.elbowB, p.handB, 0f, t); s.End();
            s.Begin(c, w, 1); LimbPath(s, p.shoulder, p.elbowF, p.handF, 0f, t); s.End();
        }

        static void Top(StrokeList s, int style, StickPose p, float time, bool animate)
        {
            if (style == 0) return;
            Color c = Cosmetics.ColorOf(CosmeticSlot.Top, style);
            Vector2 up = p.neck - p.hip;
            float L = up.magnitude, hw = TorsoHalf;
            var f = Upright(p.hip, up);
            float flap = animate ? Mathf.Sin(time * 10f) : 0f;
            if (Cosmetics.IsDarkMage(CosmeticSlot.Top, style))
            {
                // the mage robe down to the ground (the legs are hidden), wide sleeves
                float hem = animate ? Mathf.Sin(time * 8f) * 0.05f : 0f;
                // sitting on a chair, legs forward (the spirit on its chair): the robe goes over the lap and the legs,
                // not straight down to the floor in front of the chair (the lotus pose keeps the plain robe)
                bool seated = Mathf.Abs(p.kneeF.y - p.hip.y) < 0.15f && p.kneeF.x > p.hip.x + 0.2f && p.footF.y < p.kneeF.y - 0.25f;
                if (seated)
                {
                    // over the lap to the knee, then down the shins to the floor (the chair seat shows behind the legs)
                    dm.Add(f.P(-0.1f, L * 0.98f)); dm.Add(f.P(0.1f, L * 0.98f)); dm.Add(f.P(0.2f, 0.1f));
                    dm.Add(p.kneeF + new Vector2(0.12f, 0.12f)); dm.Add(p.footF + new Vector2(0.18f + hem, -0.04f));
                    dm.Add(p.footF + new Vector2(-0.14f, -0.04f)); dm.Add(p.kneeF + new Vector2(-0.12f, -0.12f));
                    dm.Add(p.hip + new Vector2(-0.05f, -0.12f)); dm.Add(f.P(-0.24f, -0.06f));
                }
                else
                {
                    dm.Add(f.P(-0.1f, L * 0.98f)); dm.Add(f.P(0.1f, L * 0.98f)); dm.Add(f.P(0.3f + hem, -0.84f));
                    dm.Add(f.P(0.05f, -0.8f)); dm.Add(f.P(-0.2f, -0.84f)); dm.Add(f.P(-0.38f - hem, -0.82f));
                }
                DarkStroke(s, 0, true);
                for (int k = 0; k < 2; k++)
                {
                    bool front = k == 1;
                    dm.Add(p.shoulder); dm.Add(front ? p.elbowF : p.elbowB); dm.Add(Vector2.Lerp(front ? p.elbowF : p.elbowB, front ? p.handF : p.handB, 0.75f));
                    DarkStroke(s, front ? 1 : -1, false, 0.16f);
                }
                return;
            }
            if (Cosmetics.IsSpartan(CosmeticSlot.Top, style))
            {
                // red cloak from the shoulders, flapping behind (faster than a cape)
                float f1 = animate ? Mathf.Sin(time * 13f) * 0.06f : 0f, f2 = animate ? Mathf.Sin(time * 13f + 1.1f) * 0.1f : 0f;
                dm.Add(f.P(0f, L * 0.96f)); dm.Add(f.P(-0.3f, L * 0.62f + f1)); dm.Add(f.P(-0.6f, 0.05f + f2)); dm.Add(f.P(-0.2f, -0.1f)); dm.Add(f.P(-0.07f, L * 0.55f));
                GoldStroke(s, Cosmetics.SpartaRed, -2, false, 0.08f);
                // bronze muscle cuirass: outline, chest curve, abs line
                dm.Add(f.P(-hw, 0.04f)); dm.Add(f.P(hw * 1.15f, 0.04f)); dm.Add(f.P(hw * 1.25f, L * 0.94f)); dm.Add(f.P(-hw * 1.1f, L * 0.94f));
                GoldStroke(s, Cosmetics.Bronze, 0, true, 0.08f);
                s.Begin(Cosmetics.SpartaGold, 0.03f, 0); s.Add(f.P(-hw * 0.6f, L * 0.62f)); s.Add(f.P(0.02f, L * 0.55f)); s.Add(f.P(hw * 1.1f, L * 0.66f)); s.End();
                Seg(s, Cosmetics.SpartaGold, 0.025f, 0, f.P(0.03f, L * 0.48f), f.P(0.03f, 0.1f));
                // a gold shimmer sweeping over the armour every 2 s
                float sweep = animate ? Mathf.Repeat(time, 2f) / 0.5f : 2f;
                if (sweep < 1f) Seg(s, Cosmetics.HotGold, 0.04f, 0, f.P(Mathf.Lerp(-hw, hw * 1.2f, sweep), 0.06f), f.P(Mathf.Lerp(-hw, hw * 1.2f, sweep) + 0.05f, L * 0.9f));
                // pteruges: leather strips at the hips, swinging with the steps
                for (int i = 0; i < 6; i++)
                {
                    float x = Mathf.Lerp(-hw, hw * 1.1f, i / 5f), swing = animate ? Mathf.Sin(time * 14f + i * 1.3f) * 0.04f : 0f;
                    Seg(s, Cosmetics.Bronze, 0.045f, 1, f.P(x, 0.03f), f.P(x + swing, -0.25f));
                }
                return;
            }
            switch (style)
            {
                case 1:   // T-SHIRT
                    TorsoOutline(s, f, c, L, 0.02f, 0.95f);
                    Sleeves(s, p, c, 0.25f, 0.13f);
                    break;
                case 2:   // TANK TOP
                    s.Begin(c, 0.06f, 0, true);
                    s.Add(f.P(-hw, 0.02f)); s.Add(f.P(hw, 0.02f)); s.Add(f.P(hw, L * 0.7f));
                    s.Add(f.P(0.04f, L * 0.95f)); s.Add(f.P(-0.04f, L * 0.95f)); s.Add(f.P(-hw, L * 0.7f));
                    s.End();
                    break;
                case 3:   // HOODIE: long sleeves and a hood behind the head
                {
                    TorsoOutline(s, f, c, L, 0.02f, 0.95f);
                    Sleeves(s, p, c, 0.92f, 0.12f);
                    var hf = Upright(p.head, up);
                    s.Begin(c, 0.065f, -2); Arc(s, hf, StickmanVisual.HeadR + 0.06f, 95f, 255f, 10); s.End();
                    break;
                }
                case 4:   // TRENCH COAT: long, the tail flaps
                    s.Begin(c, 0.06f, 0, true);
                    s.Add(f.P(-hw, L * 0.95f)); s.Add(f.P(hw, L * 0.95f)); s.Add(f.P(hw * 1.15f, -0.34f));
                    s.Add(f.P(-hw * 1.5f - 0.04f - flap * 0.05f, -0.3f));
                    s.End();
                    Seg(s, c, 0.05f, 0, f.P(0.04f, L * 0.95f), f.P(hw * 0.9f, L * 0.6f));
                    Sleeves(s, p, c, 0.9f, 0.12f);
                    break;
                case 5:   // CAPE: flies out behind
                {
                    float f1 = animate ? Mathf.Sin(time * 9f) * 0.05f : 0f, f2 = animate ? Mathf.Sin(time * 9f + 1f) * 0.09f : 0f;
                    s.Begin(c, 0.06f, -2);
                    s.Add(f.P(0f, L * 0.97f)); s.Add(f.P(-0.28f, L * 0.6f + f1)); s.Add(f.P(-0.55f, 0.1f + f2));
                    s.Add(f.P(-0.15f, -0.02f)); s.Add(f.P(-0.06f, L * 0.6f));
                    s.End();
                    break;
                }
                case 6:   // SUIT: jacket, lapel and a red tie
                    TorsoOutline(s, f, c, L, 0.0f, 0.95f);
                    Sleeves(s, p, c, 0.9f, 0.12f);
                    Seg(s, c, 0.045f, 0, f.P(0.03f, L * 0.95f), f.P(hw * 0.8f, L * 0.5f));
                    s.Begin(Tie, 0.045f, 0, true);
                    s.Add(f.P(hw * 0.9f, L * 0.9f)); s.Add(f.P(hw * 1.05f, L * 0.5f)); s.Add(f.P(hw * 0.9f, L * 0.4f)); s.Add(f.P(hw * 0.75f, L * 0.5f));
                    s.End();
                    break;
                case 7:   // STRIPES
                    TorsoOutline(s, f, c, L, 0.02f, 0.95f);
                    Sleeves(s, p, c, 0.25f, 0.13f);
                    for (int i = 0; i < 3; i++) Seg(s, Light, 0.04f, 0, f.P(-hw, L * (0.3f + i * 0.2f)), f.P(hw * 1.05f, L * (0.3f + i * 0.2f)));
                    break;
                case 8:   // SCARF: round the neck, the end flies behind
                {
                    Circle(s, f.P(0f, L * 0.92f), 0.11f, c, 0.06f, 0, 10, 0.45f);
                    float w1 = animate ? Mathf.Sin(time * 12f) * 0.04f : 0f, w2 = animate ? Mathf.Sin(time * 12f + 1.2f) * 0.06f : 0f;
                    s.Begin(c, 0.075f, -2);
                    s.Add(f.P(-0.05f, L * 0.9f)); s.Add(f.P(-0.25f, L * 0.86f + w1)); s.Add(f.P(-0.45f, L * 0.8f + w2)); s.Add(f.P(-0.62f, L * 0.83f - w1));
                    s.End();
                    break;
                }
                case 9:   // ARMOR: chest plate and shoulder guards
                    s.Begin(c, 0.06f, 0, true);
                    s.Add(f.P(-hw * 1.2f, 0.08f)); s.Add(f.P(hw * 1.35f, 0.08f)); s.Add(f.P(hw * 1.35f, L * 0.95f)); s.Add(f.P(-hw * 1.2f, L * 0.95f));
                    s.End();
                    Seg(s, c, 0.045f, 0, f.P(-hw * 1.2f, L * 0.5f), f.P(hw * 1.35f, L * 0.5f));
                    Circle(s, p.shoulder, 0.09f, c, 0.05f, -1, 8);
                    Circle(s, p.shoulder + f.x * 0.02f, 0.09f, c, 0.05f, 1, 8);
                    break;
                default:  // JERSEY with a number 10
                    TorsoOutline(s, f, c, L, 0.02f, 0.95f);
                    Sleeves(s, p, c, 0.25f, 0.13f);
                    s.Begin(Light, 0.035f, 0); s.Add(f.P(-0.09f, L * 0.6f)); s.Add(f.P(-0.05f, L * 0.68f)); s.Add(f.P(-0.05f, L * 0.32f)); s.End();
                    Circle(s, f.P(0.05f, L * 0.5f), 0.045f, Light, 0.035f, 0, 10, 2f);
                    break;
            }
        }

        // =====================================================================
        // pants
        // =====================================================================

        static void BothLegs(StrokeList s, StickPose p, Color c, float w, float t0, float t1)
        {
            s.Begin(c, w, -1); LimbPath(s, p.hip, p.kneeB, p.footB, t0, t1); s.End();
            s.Begin(c, w, 1); LimbPath(s, p.hip, p.kneeF, p.footF, t0, t1); s.End();
        }

        static void Pants(StrokeList s, int style, StickPose p)
        {
            if (style == 0 || Cosmetics.IsDarkMage(CosmeticSlot.Pants, style)) return;   // the Dark Mage robe covers the legs
            if (Cosmetics.IsSpartan(CosmeticSlot.Pants, style))
            {
                // bare legs, bronze greaves on the shins
                for (int k = 0; k < 2; k++)
                {
                    bool front = k == 1;
                    Vector2 knee = front ? p.kneeF : p.kneeB, foot = front ? p.footF : p.footB;
                    dm.Add(Vector2.Lerp(knee, foot, 0.2f)); dm.Add(Vector2.Lerp(knee, foot, 0.88f));
                    GoldStroke(s, Cosmetics.Bronze, front ? 1 : -1, false, 0.12f);
                }
                return;
            }
            Color c = Cosmetics.ColorOf(CosmeticSlot.Pants, style);
            var f = Upright(p.hip, p.neck - p.hip);
            switch (style)
            {
                case 1:   // SHORTS
                    BothLegs(s, p, c, 0.16f, 0f, 0.32f);
                    Seg(s, c, 0.07f, 0, f.P(-0.11f, 0.02f), f.P(0.11f, 0.02f));
                    break;
                case 2: BothLegs(s, p, c, 0.15f, 0f, 0.95f); break;                   // JEANS
                case 3:                                                                   // TRACKSUIT: a red stripe down the side
                    BothLegs(s, p, c, 0.14f, 0f, 0.95f);
                    BothLegs(s, p, Tie, 0.035f, 0f, 0.95f);
                    break;
                case 4:                                                                   // CARGO: with a pocket
                {
                    BothLegs(s, p, c, 0.16f, 0f, 0.9f);
                    var pf = Along(LimbAt(p.hip, p.kneeF, p.footF, 0.28f), p.kneeF - p.hip);
                    s.Begin(Light, 0.03f, 1, true);
                    s.Add(pf.P(-0.05f, -0.06f)); s.Add(pf.P(0.05f, -0.06f)); s.Add(pf.P(0.05f, 0.06f)); s.Add(pf.P(-0.05f, 0.06f));
                    s.End();
                    break;
                }
                case 5:                                                                   // KILT
                    s.Begin(c, 0.06f, 1, true);
                    s.Add(f.P(-0.15f, 0.05f)); s.Add(f.P(0.15f, 0.05f)); s.Add(f.P(0.22f, -0.32f)); s.Add(f.P(-0.22f, -0.32f));
                    s.End();
                    Seg(s, c, 0.035f, 1, f.P(-0.06f, 0.05f), f.P(-0.09f, -0.32f));
                    Seg(s, c, 0.035f, 1, f.P(0.06f, 0.05f), f.P(0.09f, -0.32f));
                    break;
                case 6: BothLegs(s, p, c, 0.115f, 0f, 1f); break;                     // LEGGINGS
                case 7:                                                                   // BELL BOTTOMS
                    BothLegs(s, p, c, 0.13f, 0f, 0.5f);
                    Flare(s, c, -1, p.kneeB, p.footB);
                    Flare(s, c, 1, p.kneeF, p.footF);
                    break;
                case 8:                                                                   // KNEE PADS
                    Circle(s, p.kneeB, 0.075f, c, 0.06f, -1, 8);
                    Circle(s, p.kneeF, 0.075f, c, 0.06f, 1, 8);
                    break;
                case 9:                                                                   // NINJA: tied at the ankles
                    BothLegs(s, p, c, 0.16f, 0f, 0.82f);
                    AnkleWrap(s, -1, p.kneeB, p.footB);
                    AnkleWrap(s, 1, p.kneeF, p.footF);
                    break;
                default: BothLegs(s, p, c, 0.15f, 0f, 0.95f); break;                  // GOLD PANTS
            }
        }

        static void Flare(StrokeList s, Color c, int layer, Vector2 knee, Vector2 foot)
        {
            var d = (foot - knee).normalized;
            var n = new Vector2(-d.y, d.x);
            s.Begin(c, 0.05f, layer, true);
            s.Add(knee + n * 0.065f); s.Add(foot + n * 0.16f); s.Add(foot - n * 0.16f); s.Add(knee - n * 0.065f);
            s.End();
        }

        static void AnkleWrap(StrokeList s, int layer, Vector2 knee, Vector2 foot)
        {
            var d = (foot - knee).normalized;
            var n = new Vector2(-d.y, d.x);
            for (int i = 0; i < 2; i++)
            {
                Vector2 at = Vector2.Lerp(knee, foot, 0.72f + i * 0.12f);
                Seg(s, Light, 0.04f, layer, at + n * 0.08f, at - n * 0.08f);
            }
        }

        // =====================================================================
        // gloves
        // =====================================================================

        static void Gloves(StrokeList s, int style, StickPose p, bool animate)
        {
            if (style == 0) return;
            if (Cosmetics.IsSpartan(CosmeticSlot.Gloves, style))
            {
                // the round aspis on the back arm
                Aspis(s, Vector2.Lerp(p.elbowB, p.handB, 0.6f), 0.27f, -1);
                // the spear in the front hand, kept roughly upright, a leaf-shaped gold tip
                Vector2 fore = (p.handF - p.elbowF).sqrMagnitude > 1e-6f ? (p.handF - p.elbowF).normalized : Vector2.up;
                Vector2 axis = Vector2.Lerp(Vector2.up, fore, 0.25f).normalized, side = new Vector2(-axis.y, axis.x);
                Vector2 butt = p.handF - axis * 0.7f, tip = p.handF + axis * 1.0f;
                Seg(s, Cosmetics.Bronze, 0.05f, 1, butt, tip);
                s.Begin(Cosmetics.SpartaGold, 0.04f, 1, true);
                s.Add(tip); s.Add(tip + axis * 0.08f + side * 0.06f); s.Add(tip + axis * 0.24f); s.Add(tip + axis * 0.08f - side * 0.06f);
                s.End();
                Seg(s, Cosmetics.HotGold, 0.03f, 1, tip + axis * 0.06f, tip + axis * 0.2f);   // the glowing edge of the blade
                return;
            }
            if (Cosmetics.IsDarkMage(CosmeticSlot.Gloves, style))
            {
                // the back hand keeps its magic glow; the front arm presses the spell book to the chest
                Glove(s, style, -1, p.elbowB, p.handB, animate);
                SpellBook(s, p);
                return;
            }
            Glove(s, style, -1, p.elbowB, p.handB, animate);
            Glove(s, style, 1, p.elbowF, p.handF, animate);
        }

        /// <summary>DARK MAGE: a closed spell book held against the chest by the front hand.</summary>
        static void SpellBook(StrokeList s, StickPose p)
        {
            Vector2 up = (p.neck - p.hip).sqrMagnitude > 1e-6f ? (p.neck - p.hip).normalized : Vector2.up;
            Vector2 side = new Vector2(up.y, -up.x);   // forward
            Vector2 c = Vector2.Lerp(p.handF, Vector2.Lerp(p.hip, p.neck, 0.7f), 0.35f) + side * 0.06f;
            float hw = 0.12f, hh = 0.16f;
            System.Func<float, float, Vector2> P = (x, y) => c + side * x + up * y;
            s.Begin(Cosmetics.DarkBlue, 0.16f, 1, true);   // the dark cover, filled by a thick stroke
            s.Add(P(-hw * 0.4f, -hh * 0.5f)); s.Add(P(hw * 0.4f, -hh * 0.5f)); s.Add(P(hw * 0.4f, hh * 0.5f)); s.Add(P(-hw * 0.4f, hh * 0.5f));
            s.End();
            s.Begin(Cosmetics.DarkLight, 0.035f, 2, true);
            s.Add(P(-hw, -hh)); s.Add(P(hw, -hh)); s.Add(P(hw, hh)); s.Add(P(-hw, hh));
            s.End();
            s.Begin(Cosmetics.DarkLight, 0.03f, 2, true);   // a rune on the cover
            s.Add(P(0f, hh * 0.55f)); s.Add(P(hw * 0.5f, 0f)); s.Add(P(0f, -hh * 0.55f)); s.Add(P(-hw * 0.5f, 0f));
            s.End();
        }

        static void Glove(StrokeList s, int style, int layer, Vector2 elbow, Vector2 hand, bool animate)
        {
            Color c = Cosmetics.ColorOf(CosmeticSlot.Gloves, style);
            var f = Along(hand, hand - elbow);
            if (Cosmetics.IsDarkMage(CosmeticSlot.Gloves, style))
            {
                // glowing hands: a flickering dark-blue magic flame
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI * 2f / 8f;
                    float rr = 0.07f + (animate ? Random.Range(0f, 0.07f) : (i % 2) * 0.04f) + (Mathf.Cos(a) < -0.3f ? 0.04f : 0f);
                    dm.Add(f.P(0.02f + Mathf.Cos(a) * rr, Mathf.Sin(a) * rr));
                }
                DarkStroke(s, layer, true, 0.07f);
                return;
            }
            switch (style)
            {
                case 1: Circle(s, f.P(0.05f, 0f), 0.1f, c, 0.07f, layer, 10); break;                    // BOXING
                case 2:                                                                                     // WHITE GLOVES
                    Circle(s, f.P(0.02f, 0f), 0.065f, c, 0.06f, layer, 8);
                    Seg(s, c, 0.05f, layer, f.P(-0.05f, 0.07f), f.P(-0.05f, -0.07f));
                    break;
                case 3:                                                                                     // CLAWS
                    for (int i = -1; i <= 1; i++)
                    {
                        float a = i * 25f * Mathf.Deg2Rad;
                        Seg(s, c, 0.035f, layer, hand, f.P(Mathf.Cos(a) * 0.2f, Mathf.Sin(a) * 0.2f));
                    }
                    break;
                case 4:                                                                                     // MITTENS
                    Circle(s, f.P(0.03f, 0f), 0.08f, c, 0.06f, layer, 8);
                    Seg(s, c, 0.045f, layer, f.P(0f, 0.05f), f.P(0.04f, 0.11f));
                    break;
                case 5:                                                                                     // GOALKEEPER
                    s.Begin(c, 0.06f, layer, true);
                    s.Add(f.P(-0.05f, -0.1f)); s.Add(f.P(0.15f, -0.1f)); s.Add(f.P(0.15f, 0.1f)); s.Add(f.P(-0.05f, 0.1f));
                    s.End();
                    break;
                case 6:                                                                                     // ROBOT
                    s.Begin(c, 0.05f, layer, true);
                    s.Add(f.P(-0.045f, -0.065f)); s.Add(f.P(0.085f, -0.065f)); s.Add(f.P(0.085f, 0.065f)); s.Add(f.P(-0.045f, 0.065f));
                    s.End();
                    Seg(s, c, 0.035f, layer, f.P(0.085f, 0.04f), f.P(0.16f, 0.04f));
                    Seg(s, c, 0.035f, layer, f.P(0.085f, -0.04f), f.P(0.16f, -0.04f));
                    break;
                case 7:                                                                                     // FINGERLESS
                    s.Begin(c, 0.12f, layer); s.Add(Vector2.Lerp(elbow, hand, 0.72f)); s.Add(f.P(0.03f, 0f)); s.End();
                    break;
                case 8:                                                                                     // WRISTBANDS
                    s.Begin(c, 0.13f, layer); s.Add(Vector2.Lerp(elbow, hand, 0.72f)); s.Add(Vector2.Lerp(elbow, hand, 0.9f)); s.End();
                    break;
                case 9:                                                                                     // FIRE FISTS: a flickering flame
                    s.Begin(c, 0.05f, layer, true);
                    for (int i = 0; i < 7; i++)
                    {
                        float a = i * Mathf.PI * 2f / 7f;
                        float rr = 0.07f + (animate ? Random.Range(0f, 0.08f) : (i % 2) * 0.05f);
                        s.Add(f.P(0.03f + Mathf.Cos(a) * rr, Mathf.Sin(a) * rr));
                    }
                    s.End();
                    break;
                default:                                                                                    // ICE FISTS: three crystals
                    Crystal(s, f.P(0.07f, 0f), f, c, layer);
                    Crystal(s, f.P(0f, 0.07f), f, c, layer);
                    Crystal(s, f.P(0f, -0.07f), f, c, layer);
                    break;
            }
        }

        static void Crystal(StrokeList s, Vector2 at, Frame f, Color c, int layer)
        {
            s.Begin(c, 0.035f, layer, true);
            s.Add(at + f.x * 0.055f); s.Add(at + f.y * 0.03f); s.Add(at - f.x * 0.04f); s.Add(at - f.y * 0.03f);
            s.End();
        }

        // =====================================================================
        // shoes
        // =====================================================================

        static readonly float[] Sneaker = { -0.06f, -0.03f, 0.16f, -0.03f, 0.15f, 0.04f, 0.03f, 0.07f, -0.06f, 0.07f };
        static readonly float[] Boot = { -0.06f, -0.035f, 0.15f, -0.035f, 0.15f, 0.04f, 0.05f, 0.06f, 0.05f, 0.22f, -0.06f, 0.22f };
        static readonly float[] HighTop = { -0.06f, -0.035f, 0.16f, -0.035f, 0.15f, 0.05f, 0.04f, 0.08f, 0.04f, 0.15f, -0.06f, 0.15f };
        static readonly float[] Skate = { -0.06f, -0.035f, 0.15f, -0.035f, 0.15f, 0.04f, 0.05f, 0.06f, 0.05f, 0.15f, -0.06f, 0.15f };
        static readonly float[] Flipper = { -0.05f, -0.01f, 0.34f, -0.05f, 0.32f, 0.04f, 0.02f, 0.07f };
        static readonly float[] Wing = { -0.05f, 0.06f, -0.17f, 0.17f, -0.13f, 0.1f, -0.21f, 0.12f, -0.07f, 0.03f };
        static readonly float[] ClownShoe = { -0.06f, -0.035f, 0.28f, -0.035f, 0.31f, 0.04f, 0.2f, 0.09f, 0.02f, 0.07f };
        static readonly Color Flame = new Color(1f, 0.85f, 0.25f);

        static void Shoes(StrokeList s, int style, StickPose p, bool animate)
        {
            if (style == 0) return;
            Shoe(s, style, -1, p.kneeB, p.footB, animate);
            Shoe(s, style, 1, p.kneeF, p.footF, animate);
        }

        static void Shoe(StrokeList s, int style, int layer, Vector2 knee, Vector2 foot, bool animate)
        {
            Color c = Cosmetics.ColorOf(CosmeticSlot.Shoes, style);
            Vector2 down = (foot - knee).sqrMagnitude > 1e-6f ? (foot - knee).normalized : Vector2.down;
            var f = new Frame { o = foot, x = new Vector2(-down.y, down.x), y = -down };   // x = toes, y = up the shin
            const float w = 0.05f;
            if (Cosmetics.IsDarkMage(CosmeticSlot.Shoes, style)) { DarkPoly(s, f, layer, true, MageBoot, 0.07f); return; }   // pointed, curled mage boots
            if (Cosmetics.IsSpartan(CosmeticSlot.Shoes, style))
            {
                // sandals: a sole and straps criss-crossing up to just below the knee
                Seg(s, Cosmetics.Bronze, 0.05f, layer, f.P(-0.07f, -0.035f), f.P(0.17f, -0.035f));
                for (int i = 0; i <= 6; i++) dm.Add(f.P(i % 2 == 0 ? -0.04f : 0.06f, -0.01f + i * 0.055f));
                GoldStroke(s, Cosmetics.Bronze, layer, false, 0.04f);
                return;
            }
            switch (style)
            {
                case 1: Poly(s, f, c, w, layer, true, Sneaker); break;
                case 2: Poly(s, f, c, w, layer, true, Boot); break;
                case 3:
                    Poly(s, f, c, w, layer, true, HighTop);
                    Seg(s, Light, 0.03f, layer, f.P(0f, 0.05f), f.P(0.03f, 0.13f));
                    break;
                case 4:   // ROLLER SKATES
                    Poly(s, f, c, w, layer, true, Skate);
                    Circle(s, f.P(-0.01f, -0.08f), 0.035f, Flame, 0.03f, layer, 8);
                    Circle(s, f.P(0.11f, -0.08f), 0.035f, Flame, 0.03f, layer, 8);
                    break;
                case 5: Poly(s, f, c, w, layer, true, Flipper); break;
                case 6:   // ROCKET: a flame from the heel
                {
                    Poly(s, f, c, w, layer, true, Sneaker);
                    float fl = animate ? Random.Range(0f, 0.12f) : 0.06f;
                    s.Begin(Flame, 0.04f, layer, true);
                    s.Add(f.P(-0.06f, 0.03f)); s.Add(f.P(-0.14f - fl, 0f)); s.Add(f.P(-0.06f, -0.03f));
                    s.End();
                    break;
                }
                case 7:   // SPRING
                    Poly(s, f, c, w, layer, true, Sneaker);
                    s.Begin(Light, 0.03f, layer);
                    for (int i = 0; i <= 5; i++) s.Add(f.P(i % 2 == 0 ? 0f : 0.1f, -0.035f - i * 0.013f));
                    s.End();
                    break;
                case 8:   // WINGED
                    Poly(s, f, c, w, layer, true, Sneaker);
                    Poly(s, f, Flame, 0.035f, layer, true, Wing);
                    break;
                case 9: Poly(s, f, c, w, layer, true, ClownShoe); break;
                default:  // NEON SOLES
                    Seg(s, c, 0.07f, layer, f.P(-0.07f, -0.035f), f.P(0.17f, -0.035f));
                    Poly(s, f, c, 0.03f, layer, true, Sneaker);
                    break;
            }
        }

        // =====================================================================
        // trails
        // =====================================================================

        static readonly Color[] RainbowColors =
        {
            new Color(1f, 0.25f, 0.3f), new Color(1f, 0.6f, 0.15f), new Color(1f, 0.92f, 0.25f),
            new Color(0.35f, 1f, 0.45f), new Color(0.3f, 0.6f, 1f), new Color(0.7f, 0.4f, 1f),
        };

        /// <summary>Sets up a TrailRenderer for a trail style (0 = no trail). `alpha` = see-through ghosts.</summary>
        public static void SetupTrail(TrailRenderer tr, int style, float alpha)
        {
            // DARK MAGE has no streak: StickmanOutfit sends dark flames up off the whole body instead
            tr.enabled = style != 0 && !Cosmetics.IsDarkMage(CosmeticSlot.Trail, style) && !Cosmetics.IsSpartan(CosmeticSlot.Trail, style);
            if (!tr.enabled) return;
            Color c = Cosmetics.ColorOf(CosmeticSlot.Trail, style);
            float w0 = 0.12f, w1 = 0f, time = 0.4f, glow = 2f;
            var g = new Gradient();
            GradientColorKey[] ck;
            GradientAlphaKey[] ak = { new GradientAlphaKey(alpha, 0f), new GradientAlphaKey(0f, 1f) };
            switch (style)
            {
                case 2:   // FIRE
                    ck = new[] { new GradientColorKey(new Color(1f, 0.9f, 0.3f), 0f), new GradientColorKey(new Color(1f, 0.45f, 0.1f), 0.4f), new GradientColorKey(new Color(1f, 0.15f, 0.1f), 1f) };
                    w0 = 0.35f; time = 0.3f;
                    break;
                case 3:   // RAINBOW
                    ck = new GradientColorKey[RainbowColors.Length];
                    for (int i = 0; i < ck.Length; i++) ck[i] = new GradientColorKey(RainbowColors[i], i / (float)(ck.Length - 1));
                    w0 = 0.25f; w1 = 0.15f; time = 0.5f;
                    break;
                case 5:   // GHOST: a wide pale shadow of the body
                    ck = new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) };
                    ak = new[] { new GradientAlphaKey(alpha * 0.35f, 0f), new GradientAlphaKey(0f, 1f) };
                    w0 = 0.7f; w1 = 0.2f; time = 0.25f; glow = 1.2f;
                    break;
                case 7:   // ICE
                    ck = new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(c, 1f) };
                    w0 = 0.22f; w1 = 0.02f; time = 0.45f;
                    break;
                case 9:   // NIGHT
                    ck = new[] { new GradientColorKey(new Color(0.75f, 0.4f, 1f), 0f), new GradientColorKey(new Color(0.25f, 0.35f, 1f), 1f) };
                    w0 = 0.3f; w1 = 0.05f; time = 0.5f;
                    break;
                case 10:  // CANDY: pink and white stripes
                    ck = new GradientColorKey[8];
                    for (int i = 0; i < ck.Length; i++) ck[i] = new GradientColorKey(i % 2 == 0 ? c : Color.white, i / 7f);
                    g.mode = GradientMode.Fixed;
                    w0 = 0.2f; w1 = 0.1f; time = 0.45f;
                    break;
                default:  // CYAN STREAK, LIGHTNING, TOXIC, GOLD: one colour (lightning / toxic / gold also move the emitter)
                    ck = new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) };
                    if (style == 1) { w0 = 0.08f; time = 0.35f; }
                    else if (style == 4) { w0 = 0.1f; w1 = 0.04f; time = 0.3f; glow = 2.5f; }
                    else if (style == 6) { w0 = 0.2f; w1 = 0.05f; time = 0.4f; }
                    else { w0 = 0.14f; w1 = 0.02f; time = 0.5f; glow = 2.4f; }
                    break;
            }
            g.SetKeys(ck, ak);
            tr.colorGradient = g;
            tr.widthCurve = AnimationCurve.Linear(0f, w0, 1f, w1);
            tr.widthMultiplier = 1f;
            tr.time = time;
            tr.sharedMaterial = NeonDraw.GetMaterial(NeonDraw.Hdr(Color.white, glow));
        }

        /// <summary>Where the trail is emitted from this frame, relative to the hips (lightning zig-zags,
        /// toxic and gold wave).</summary>
        public static Vector2 TrailWiggle(int style, float time)
        {
            if (style == 4) return new Vector2(0f, Random.Range(-0.18f, 0.18f));
            if (style == 6) return new Vector2(0f, Mathf.Sin(time * 14f) * 0.1f);
            if (style == 8) return new Vector2(0f, Mathf.Sin(time * 22f) * 0.05f);
            return Vector2.zero;
        }

        // =====================================================================
        // shield shapes
        // =====================================================================

        static readonly Dictionary<int, Vector3[]> shieldBuffers = new Dictionary<int, Vector3[]>();
        static readonly List<Vector3> shieldPts = new List<Vector3>(64);

        static Vector3[] Buffer(int n)
        {
            Vector3[] b;
            if (!shieldBuffers.TryGetValue(n, out b)) { b = new Vector3[n]; shieldBuffers[n] = b; }
            return b;
        }

        static void Polygon(Vector2 c, float r, int sides, float rotDeg, float squashY = 1f)
        {
            for (int i = 0; i < sides; i++)
            {
                float a = (rotDeg + i * 360f / sides) * Mathf.Deg2Rad;
                shieldPts.Add(new Vector3(c.x + Mathf.Cos(a) * r, c.y + Mathf.Sin(a) * r * squashY, 0f));
            }
        }

        /// <summary>One shield bubble of a style and size. Returns the points (a shared buffer: use them at once)
        /// and whether the line closes on itself.</summary>
        public static Vector3[] ShieldShape(int style, Vector2 c, float r, float time, out bool loop)
        {
            shieldPts.Clear();
            loop = true;
            if (Cosmetics.IsDarkMage(CosmeticSlot.Shield, style))
            {
                // a ring of dark flames licking outwards
                for (int i = 0; i < 48; i++)
                {
                    float a = i * Mathf.PI * 2f / 48f;
                    float lick = Mathf.Abs(Mathf.Sin(a * 6f + time * 7f)) * 0.14f + (i % 2 == 0 ? 0.05f : 0f) + Random.Range(0f, 0.03f);
                    float rr = r * (1f + lick);
                    shieldPts.Add(new Vector3(c.x + Mathf.Cos(a) * rr, c.y + Mathf.Sin(a) * rr, 0f));
                }
                var db = Buffer(shieldPts.Count);
                shieldPts.CopyTo(db);
                return db;
            }
            switch (style)
            {
                case 1: Polygon(c, r * 1.05f, 6, 0f); break;                        // HEXAGON
                case 2: Polygon(c, r * 1.15f, 4, 45f); break;                       // SQUARE
                case 3: Polygon(c, r * 1.05f, 4, 90f, 1.15f); break;                // DIAMOND
                case 4:                                                              // STAR
                    for (int i = 0; i < 10; i++)
                    {
                        float a = (90f + i * 36f) * Mathf.Deg2Rad, rr = i % 2 == 0 ? r * 1.2f : r * 0.62f;
                        shieldPts.Add(new Vector3(c.x + Mathf.Cos(a) * rr, c.y + Mathf.Sin(a) * rr, 0f));
                    }
                    break;
                case 5: Polygon(c, r * 1.3f, 3, 90f); break;                        // TRIANGLE
                case 6:                                                              // SPINNER: a notched ring that turns
                    for (int i = 0; i < 48; i++)
                    {
                        float a = i * Mathf.PI * 2f / 48f + time * 1.5f;
                        float rr = (i / 3) % 2 == 0 ? r : r * 0.9f;
                        shieldPts.Add(new Vector3(c.x + Mathf.Cos(a) * rr, c.y + Mathf.Sin(a) * rr, 0f));
                    }
                    break;
                case 7:                                                              // HEART
                    for (int i = 0; i < 40; i++)
                    {
                        float t = i * Mathf.PI * 2f / 40f;
                        float x = 16f * Mathf.Pow(Mathf.Sin(t), 3f);
                        float y = 13f * Mathf.Cos(t) - 5f * Mathf.Cos(2f * t) - 2f * Mathf.Cos(3f * t) - Mathf.Cos(4f * t);
                        shieldPts.Add(new Vector3(c.x + x / 16f * r * 1.15f, c.y + y / 16f * r * 1.15f + r * 0.1f, 0f));
                    }
                    break;
                case 8: Polygon(c, r * 1.05f, 8, 22.5f); break;                     // OCTAGON
                case 9:                                                              // WOBBLE: a jelly bubble
                    for (int i = 0; i < 36; i++)
                    {
                        float a = i * Mathf.PI * 2f / 36f;
                        float rr = r * (1f + 0.07f * Mathf.Sin(5f * a + time * 4f));
                        shieldPts.Add(new Vector3(c.x + Mathf.Cos(a) * rr, c.y + Mathf.Sin(a) * rr, 0f));
                    }
                    break;
                case 10:                                                             // ATOM: two crossed orbits, one line
                {
                    loop = false;
                    float ea = r * 1.2f, eb = r * 0.5f;
                    for (int k = 0; k < 2; k++)
                    {
                        float th = (k == 0 ? 45f : -45f) * Mathf.Deg2Rad, cs = Mathf.Cos(th), sn = Mathf.Sin(th);
                        // start both orbits where they cross the x axis on the right, so the line joins up
                        float t0 = Mathf.Atan(-(ea / eb) * Mathf.Tan(th));
                        if (ea * Mathf.Cos(t0) * cs - eb * Mathf.Sin(t0) * sn < 0f) t0 += Mathf.PI;
                        for (int i = 0; i <= 32; i++)
                        {
                            float t = t0 + i * Mathf.PI * 2f / 32f;
                            float x = ea * Mathf.Cos(t), y = eb * Mathf.Sin(t);
                            shieldPts.Add(new Vector3(c.x + x * cs - y * sn, c.y + x * sn + y * cs, 0f));
                        }
                    }
                    break;
                }
                default:                                                             // CLASSIC circle
                    for (int i = 0; i < 28; i++)
                    {
                        float a = i * Mathf.PI * 2f / 28f;
                        shieldPts.Add(new Vector3(c.x + Mathf.Cos(a) * r, c.y + Mathf.Sin(a) * r, 0f));
                    }
                    break;
            }
            var b = Buffer(shieldPts.Count);
            shieldPts.CopyTo(b);
            return b;
        }

        /// <summary>Shield styles that move and have to be redrawn every frame.</summary>
        public static bool ShieldAnimated(int style) { return style == 6 || style == 9 || Cosmetics.IsDarkMage(CosmeticSlot.Shield, style); }
    }
}
