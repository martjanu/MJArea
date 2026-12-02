using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// GALAXY RUN: the neon hoverboard under a stickman (StickmanVisual.Board). A curved deck with an underglow, a
    /// thruster flame at the tail, and a soft bob. Lying on it (the SPEED BOOST) the flame roars.
    /// </summary>
    public class HoverBoard : MonoBehaviour
    {
        static readonly Color Deck = new Color(0.13f, 0.9f, 1f), Rim = new Color(1f, 0.24f, 0.66f), Flame = new Color(0.45f, 0.75f, 1f, 0.8f);
        ParticleSystem thruster;
        SpriteRenderer glow;
        float age;
        public bool Prone;

        public static HoverBoard Make(Transform rider, float y, int order)
        {
            var go = new GameObject("HoverBoard");
            go.transform.SetParent(rider, false);
            go.transform.localPosition = new Vector3(0f, y, 0f);
            go.transform.localScale = new Vector3(1.35f, 1.2f, 1f);   // a real board under the feet, easy to see
            var b = go.AddComponent<HoverBoard>();
            var t = go.transform;
            // the deck: a long low shape with an upturned nose
            NeonDraw.Line(t, "Deck", NeonDraw.Hdr(Deck, 2.4f), 0.1f, false, new[]
            {
                new Vector3(-0.78f, 0.02f), new Vector3(-0.7f, -0.04f), new Vector3(0.55f, -0.04f), new Vector3(0.72f, 0f), new Vector3(0.82f, 0.1f),
            }, order);
            NeonDraw.Line(t, "Rim", NeonDraw.Hdr(Rim, 1.8f), 0.035f, false, new[]
            {
                new Vector3(-0.72f, -0.1f), new Vector3(0.5f, -0.1f), new Vector3(0.66f, -0.06f),
            }, order);
            b.glow = NeonDraw.Fill(t, "Underglow", new Vector2(0f, -0.2f), new Vector2(1.3f, 0.14f), new Color(Deck.r, Deck.g, Deck.b, 0.25f), order - 1);
            b.thruster = Particles.DarkFlames(t, new Vector3(-0.82f, -0.03f, 0f), 30f, new Vector3(0.05f, 0.06f, 0.01f), 0.3f, 0.16f, order - 1);
            var main = b.thruster.main;
            main.startColor = Flame;
            var vel = b.thruster.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(-3.5f, -2f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
            return b;
        }

        void Update()
        {
            age += Time.deltaTime;
            if (glow != null)
            {
                var c = glow.color;
                c.a = 0.18f + 0.1f * Mathf.Sin(age * 7f) + (Prone ? 0.15f : 0f);
                glow.color = c;
            }
            if (thruster != null)
            {
                var em = thruster.emission;
                em.rateOverTime = Prone ? 90f : 30f;
                var main = thruster.main;
                main.startColor = Prone ? new Color(1f, 0.6f, 0.25f, 0.9f) : Flame;
            }
        }
    }
}
