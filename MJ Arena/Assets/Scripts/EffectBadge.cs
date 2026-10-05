using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// A round neon badge above a runner's name showing the box effect it has right now, with a ring
    /// that runs down as the effect wears off (blinks in the last 2 seconds). Used for your runner,
    /// bots and other players' ghosts.
    /// </summary>
    public class EffectBadge : MonoBehaviour
    {
        const float Height = 2.4f;    // above the runner's centre (the name tag sits at 1.4)
        const float RingRadius = 0.5f;
        const float IconScale = 1.45f;   // icons are drawn ~0.45 m wide, shown bigger
        const int RingSegments = 40;

        Transform target;
        LineRenderer ring, ringBack;
        LineRenderer disc;
        readonly Dictionary<BoxEffect, GameObject> icons = new Dictionary<BoxEffect, GameObject>();
        readonly Vector3[] ringPts = new Vector3[RingSegments + 1];
        BoxEffect shown = BoxEffect.None;
        float pop;   // grows in when a new effect appears

        public static EffectBadge Create(Transform follow)
        {
            var go = new GameObject("EffectBadge");
            var b = go.AddComponent<EffectBadge>();
            b.target = follow;
            b.Build();
            go.SetActive(false);
            return b;
        }

        public void Follow(Transform follow) { target = follow; }

        void Build()
        {
            // dark disc (a thick circle line) so the icon reads on any background
            disc = NeonDraw.Line(transform, "Disc", new Color(0.03f, 0.03f, 0.07f, 0.82f), RingRadius, true,
                NeonDraw.CirclePoints(Vector2.zero, RingRadius * 0.5f, 24), 38);
            ringBack = NeonDraw.Line(transform, "RingBack", new Color(1f, 1f, 1f, 0.16f), 0.05f, true,
                NeonDraw.CirclePoints(Vector2.zero, RingRadius, 32), 39);
            ring = NeonDraw.Line(transform, "Ring", Color.white, 0.075f, false, new[] { Vector3.zero, Vector3.zero }, 40);
        }

        /// <summary>Show this effect with this much of it left (1 = just taken, 0 = over). None hides the badge.</summary>
        public void Show(BoxEffect e, float left, bool flipped)
        {
            bool on = e != BoxEffect.None && e != BoxEffect.Teleport && target != null;
            if (gameObject.activeSelf != on) gameObject.SetActive(on);
            if (!on) { shown = BoxEffect.None; return; }

            if (e != shown)
            {
                foreach (var kv in icons) kv.Value.SetActive(false);
                Icon(e).SetActive(true);
                var mat = NeonDraw.GetMaterial(NeonDraw.Hdr(BoxEffects.ColorOf(e), 2.2f));
                ring.sharedMaterial = mat;
                shown = e;
                pop = 0f;
            }

            // ring: clockwise from the top, shrinking as time runs out
            left = Mathf.Clamp01(left);
            int n = Mathf.Max(2, Mathf.CeilToInt(RingSegments * left) + 1);
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.PI * 0.5f - (i / (float)(n - 1)) * left * Mathf.PI * 2f;
                ringPts[i] = new Vector3(Mathf.Cos(a) * RingRadius, Mathf.Sin(a) * RingRadius, 0f);
            }
            ring.positionCount = n;
            ring.SetPositions(ringPts);

            pop = Mathf.MoveTowards(pop, 1f, Time.deltaTime * 6f);
            float s = Mathf.SmoothStep(0.3f, 1f, pop) + (pop < 1f ? Mathf.Sin(pop * Mathf.PI) * 0.25f : 0f);
            // last 2 seconds: blink so you notice it's ending
            bool ending = left * BoxEffects.EffectSeconds < 2f;
            if (ending) s *= 0.9f + 0.1f * Mathf.Sin(Time.time * 18f);
            bool blinkOff = ending && Mathf.Repeat(Time.time * 4f, 1f) < 0.3f;
            var icon = icons[e];
            if (icon.activeSelf == blinkOff) icon.SetActive(!blinkOff);
            transform.localScale = new Vector3(s, s, 1f);
            Place(flipped);
        }

        void LateUpdate() { if (shown != BoxEffect.None) Place(lastFlipped); }

        bool lastFlipped;
        void Place(bool flipped)
        {
            lastFlipped = flipped;
            if (target == null) return;
            transform.position = target.position + Vector3.up * Height * (flipped ? -1f : 1f);
        }

        // ---------- the icons (simple neon line drawings, ~0.5 m) ----------

        GameObject Icon(BoxEffect e)
        {
            GameObject go;
            if (icons.TryGetValue(e, out go)) return go;
            go = new GameObject("Icon_" + e);
            go.transform.SetParent(transform, false);
            go.transform.localScale = new Vector3(IconScale, IconScale, 1f);
            Color c = NeonDraw.Hdr(BoxEffects.ColorOf(e), 2.4f);
            const float w = 0.055f;
            switch (e)
            {
                case BoxEffect.Shield:
                    L(go, c, w, true, P(0f, 0.22f), P(0.18f, 0.15f), P(0.17f, -0.03f), P(0f, -0.22f), P(-0.17f, -0.03f), P(-0.18f, 0.15f));
                    L(go, c, w * 0.8f, false, P(-0.07f, 0f), P(-0.01f, -0.06f), P(0.09f, 0.07f));   // tick
                    break;
                case BoxEffect.DoubleJump:
                    L(go, c, w, false, P(-0.16f, 0.02f), P(0f, 0.17f), P(0.16f, 0.02f));
                    L(go, c, w, false, P(-0.16f, -0.14f), P(0f, 0.01f), P(0.16f, -0.14f));
                    break;
                case BoxEffect.Fog:
                    for (int k = -1; k <= 1; k++) L(go, c, w, false, Wave(k * 0.11f, 0.2f, 0.035f));
                    break;
                case BoxEffect.SafetyNet:
                    L(go, c, w, false, Sag(-0.21f, 0.21f, -0.02f, 0.07f));                           // the springy mat
                    L(go, c, w * 0.8f, false, P(-0.17f, -0.04f), P(-0.21f, -0.2f));
                    L(go, c, w * 0.8f, false, P(0.17f, -0.04f), P(0.21f, -0.2f));
                    L(go, c, w * 0.8f, false, P(0f, -0.02f), P(0f, 0.2f));                          // bounce up arrow
                    L(go, c, w * 0.8f, false, P(-0.07f, 0.13f), P(0f, 0.2f), P(0.07f, 0.13f));
                    break;
                case BoxEffect.SecondLife:
                    L(go, c, w, true, Heart(0.0125f));
                    break;
                case BoxEffect.Glide:
                    L(go, c, w, false, Arc(new Vector2(0f, 0.02f), 0.2f, 0f, 180f, 14));           // parachute canopy
                    L(go, c, w * 0.7f, false, P(-0.2f, 0.02f), P(0f, -0.18f), P(0.2f, 0.02f));
                    L(go, c, w * 0.7f, false, P(0f, 0.22f), P(0f, -0.18f));
                    break;
                case BoxEffect.JumpGuide:
                    for (int i = 0; i < 6; i++)
                    {
                        float t = i / 5f, x = Mathf.Lerp(-0.2f, 0.14f, t), y = -0.12f + 0.32f * t * (1f - t) * 1.6f;
                        L(go, c, 0.05f, true, NeonDraw.CirclePoints(new Vector2(x, y), 0.012f, 5));
                    }
                    L(go, c, w * 0.8f, true, NeonDraw.CirclePoints(new Vector2(0.17f, -0.13f), 0.06f, 12));
                    break;
            }
            go.SetActive(false);
            icons[e] = go;
            return go;
        }

        static Vector3 P(float x, float y) { return new Vector3(x, y, 0f); }

        static void L(GameObject parent, Color c, float width, bool loop, params Vector3[] pts)
        {
            NeonDraw.Line(parent.transform, "L", c, width, loop, pts, 41);
        }

        static Vector3[] Wave(float y, float half, float amp)
        {
            var p = new Vector3[13];
            for (int i = 0; i < p.Length; i++)
            {
                float t = i / (float)(p.Length - 1);
                p[i] = new Vector3(Mathf.Lerp(-half, half, t), y + Mathf.Sin(t * Mathf.PI * 2f) * amp, 0f);
            }
            return p;
        }

        static Vector3[] Sag(float x0, float x1, float y, float depth)
        {
            var p = new Vector3[11];
            for (int i = 0; i < p.Length; i++)
            {
                float t = i / (float)(p.Length - 1);
                p[i] = new Vector3(Mathf.Lerp(x0, x1, t), y - depth * Mathf.Sin(t * Mathf.PI), 0f);
            }
            return p;
        }

        static Vector3[] Arc(Vector2 c, float r, float a0, float a1, int n)
        {
            var p = new Vector3[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.Deg2Rad * Mathf.Lerp(a0, a1, i / (float)n);
                p[i] = new Vector3(c.x + Mathf.Cos(a) * r, c.y + Mathf.Sin(a) * r, 0f);
            }
            return p;
        }

        static Vector3[] Heart(float k)
        {
            var p = new Vector3[28];
            for (int i = 0; i < p.Length; i++)
            {
                float t = i / (float)p.Length * Mathf.PI * 2f;
                float x = 16f * Mathf.Pow(Mathf.Sin(t), 3f);
                float y = 13f * Mathf.Cos(t) - 5f * Mathf.Cos(2f * t) - 2f * Mathf.Cos(3f * t) - Mathf.Cos(4f * t);
                p[i] = new Vector3(x * k, y * k + 0.02f, 0f);
            }
            return p;
        }
    }
}
