using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// MARATHON 10 KM: the fired SPEED BOOST has to be seen from far away (developer 2026-12-01). While it runs, the
    /// runner gets long flickering speed streaks behind it, a pulsing glow ring and a stream of flame sparks. Works on
    /// your own runner, on bots and on other players' ghosts (`active` says when).
    /// </summary>
    public class BoostTrail : MonoBehaviour
    {
        /// <summary>Is the boost on right now (read every frame).</summary>
        public System.Func<bool> active;

        const int Streaks = 6;
        static readonly Color Hot = new Color(1f, 0.55f, 0.15f), Core = new Color(0.35f, 0.95f, 1f);
        readonly LineRenderer[] streaks = new LineRenderer[Streaks];
        readonly float[] seed = new float[Streaks];
        LineRenderer ring;
        ParticleSystem sparks;
        bool on, built;

        /// <summary>Puts a trail on this runner / ghost (once).</summary>
        public static BoostTrail On(Transform t, System.Func<bool> active)
        {
            var b = t.GetComponent<BoostTrail>();
            if (b == null) b = t.gameObject.AddComponent<BoostTrail>();
            b.active = active;
            return b;
        }

        void Build()
        {
            built = true;
            for (int i = 0; i < Streaks; i++)
            {
                var c = i % 2 == 0 ? Hot : Core;
                streaks[i] = NeonDraw.Line(transform, "BoostStreak", NeonDraw.Hdr(c, 2.2f, 0.85f), 0.06f, false, new Vector3[2], 18);
                seed[i] = i * 1.37f;
            }
            ring = NeonDraw.Line(transform, "BoostRing", NeonDraw.Hdr(Hot, 2.4f, 0.8f), 0.07f, true, NeonDraw.CirclePoints(new Vector2(0f, 0.2f), 0.85f, 24), 18);
            sparks = Particles.DarkFlames(transform, new Vector3(-0.5f, 0.1f, 0f), 60f, new Vector3(0.3f, 0.9f, 0.01f), 0.4f, 0.3f, 17);
            var m = sparks.main;
            m.startColor = new ParticleSystem.MinMaxGradient(Hot, new Color(1f, 0.9f, 0.4f));
            m.simulationSpace = ParticleSystemSimulationSpace.World;   // they stay behind as you rush on
            Show(false);
        }

        void Show(bool v)
        {
            on = v;
            foreach (var s in streaks) if (s != null) s.enabled = v;
            if (ring != null) ring.enabled = v;
            if (sparks != null) { var e = sparks.emission; e.enabled = v; }
        }

        void LateUpdate()
        {
            bool want = active != null && active();
            if (want && !built) Build();
            if (!built) return;
            if (want != on) Show(want);
            if (!want) return;
            float t = Time.time;
            // streaks behind the runner (local space: the runner faces right), each flickering in length
            float flip = Mathf.Sign(transform.lossyScale.y == 0f ? 1f : transform.lossyScale.y);
            for (int i = 0; i < Streaks; i++)
            {
                float y = (-0.6f + i * 0.28f) * flip;
                float len = 2.2f + 1.6f * Mathf.PerlinNoise(t * 6f, seed[i]);
                float x0 = -0.45f - 0.2f * Mathf.PerlinNoise(seed[i], t * 5f);
                streaks[i].SetPosition(0, new Vector3(x0, y, 0f));
                streaks[i].SetPosition(1, new Vector3(x0 - len, y, 0f));
            }
            float pulse = 1f + 0.12f * Mathf.Sin(t * 14f);
            ring.transform.localScale = new Vector3(pulse, pulse, 1f);
        }
    }
}
