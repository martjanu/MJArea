using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// GALAXY RUN's starter (developer 2026-12-01): a little space station floating over the start line, an astronaut
    /// on its deck with a flare pistol. Every time a runner sets off (everyone at once, or one by one in the pursuit)
    /// the astronaut raises the pistol and fires a flare - the signal to go. Drawn in code, no colliders.
    /// </summary>
    public class GalaxyStarter : MonoBehaviour
    {
        static GalaxyStarter current;
        Transform arm, pistol;
        float raise, lastFire = -10f;

        /// <summary>Puts the station over the start (x = the start line) or removes it.</summary>
        public static void Build(Transform parent, float x, float groundY, bool on)
        {
            if (current != null) { Destroy(current.gameObject); current = null; }
            if (!on) return;
            var go = new GameObject("GalaxyStarter");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x + 2.5f, groundY + 5.6f, 0f);
            current = go.AddComponent<GalaxyStarter>();
            current.Draw();
        }

        /// <summary>A runner sets off: the astronaut fires a flare (a few starts in the same moment = one shot).</summary>
        public static void Fire()
        {
            if (current == null || Time.time - current.lastFire < 0.15f) return;
            current.lastFire = Time.time;
            current.raise = 1f;
            var muzzle = current.pistol.position + current.pistol.right * 0.25f;
            Explosion.Spawn(muzzle, new Color(1f, 0.35f, 0.3f), 0.8f, 0.3f);
            Particles.Burst(muzzle, new Color(1f, 0.5f, 0.3f), 18, 6f, 0.1f, 0.6f, Particles.Tex.Spark, 0f);
            Flare.Launch(current.transform, muzzle);
        }

        void Draw()
        {
            var t = transform;
            Color hull = new Color(0.75f, 0.8f, 0.95f), glow = new Color(0.13f, 0.9f, 1f), panel = new Color(0.25f, 0.45f, 1f);
            // the deck and the module under it
            NeonDraw.Line(t, "Deck", NeonDraw.Hdr(glow, 1.8f), 0.07f, false, new[] { new Vector3(-1.3f, 0f), new Vector3(1.3f, 0f) }, 15);
            NeonDraw.Line(t, "Module", NeonDraw.Hdr(hull, 1.2f), 0.05f, true, new[] { new Vector3(-0.9f, -0.05f), new Vector3(0.9f, -0.05f), new Vector3(0.7f, -0.7f), new Vector3(-0.7f, -0.7f) }, 15);
            NeonDraw.Fill(t, "ModuleFill", new Vector2(0f, -0.37f), new Vector2(1.5f, 0.6f), new Color(0.08f, 0.1f, 0.18f, 0.95f), 14);
            for (int i = -1; i <= 1; i++) NeonDraw.Line(t, "Window", NeonDraw.Hdr(new Color(1f, 0.85f, 0.4f), 1.5f), 0.05f, true, SpartaLook.Circle(new Vector2(i * 0.4f, -0.38f), 0.1f, 10), 16);
            // solar panels on struts
            NeonDraw.Line(t, "Strut", NeonDraw.Hdr(hull, 1f), 0.04f, false, new[] { new Vector3(-0.9f, -0.35f), new Vector3(-1.6f, -0.35f) }, 15);
            NeonDraw.Line(t, "Strut2", NeonDraw.Hdr(hull, 1f), 0.04f, false, new[] { new Vector3(0.9f, -0.35f), new Vector3(1.6f, -0.35f) }, 15);
            NeonDraw.Fill(t, "Panel", new Vector2(-2.1f, -0.35f), new Vector2(1f, 0.5f), new Color(panel.r, panel.g, panel.b, 0.8f), 14);
            NeonDraw.Fill(t, "Panel2", new Vector2(2.1f, -0.35f), new Vector2(1f, 0.5f), new Color(panel.r, panel.g, panel.b, 0.8f), 14);
            // a blinking beacon on the antenna
            NeonDraw.Line(t, "Antenna", NeonDraw.Hdr(hull, 1f), 0.03f, false, new[] { new Vector3(0.9f, 0f), new Vector3(1.1f, 0.6f) }, 15);
            var beacon = NeonDraw.Fill(t, "Beacon", new Vector2(1.1f, 0.62f), new Vector2(0.1f, 0.1f), new Color(1f, 0.25f, 0.3f), 16);
            beacon.gameObject.AddComponent<StarTwinkle>().seed = 1.3f;
            // the astronaut: a white suit, a big helmet with a cyan visor, a backpack
            var a = new GameObject("Astronaut").transform;
            a.SetParent(t, false);
            a.localPosition = new Vector3(-0.3f, 0f, 0f);
            Color suit = new Color(0.95f, 0.97f, 1f);
            NeonDraw.Line(a, "LegL", NeonDraw.Hdr(suit, 1.3f), 0.09f, false, new[] { new Vector3(0f, 0.5f), new Vector3(-0.12f, 0.25f), new Vector3(-0.15f, 0f) }, 17);
            NeonDraw.Line(a, "LegR", NeonDraw.Hdr(suit, 1.3f), 0.09f, false, new[] { new Vector3(0f, 0.5f), new Vector3(0.12f, 0.25f), new Vector3(0.15f, 0f) }, 17);
            NeonDraw.Line(a, "Body", NeonDraw.Hdr(suit, 1.3f), 0.16f, false, new[] { new Vector3(0f, 0.5f), new Vector3(0f, 0.95f) }, 17);
            NeonDraw.Fill(a, "Pack", new Vector2(-0.14f, 0.75f), new Vector2(0.14f, 0.35f), new Color(0.6f, 0.65f, 0.75f), 16);
            NeonDraw.Line(a, "Helmet", NeonDraw.Hdr(suit, 1.4f), 0.06f, true, SpartaLook.Circle(new Vector2(0f, 1.17f), 0.2f, 16), 17);
            NeonDraw.Line(a, "Visor", NeonDraw.Hdr(new Color(0.2f, 0.85f, 1f), 2f), 0.08f, false, new[] { new Vector3(0.02f, 1.22f), new Vector3(0.15f, 1.18f), new Vector3(0.12f, 1.1f) }, 18);
            NeonDraw.Line(a, "ArmL", NeonDraw.Hdr(suit, 1.3f), 0.08f, false, new[] { new Vector3(0f, 0.9f), new Vector3(-0.15f, 0.7f), new Vector3(-0.1f, 0.55f) }, 17);
            // the pistol arm pivots at the shoulder
            arm = new GameObject("Arm").transform;
            arm.SetParent(a, false);
            arm.localPosition = new Vector3(0.02f, 0.9f, 0f);
            NeonDraw.Line(arm, "ArmR", NeonDraw.Hdr(suit, 1.3f), 0.08f, false, new[] { Vector3.zero, new Vector3(0.38f, 0f) }, 17);
            pistol = new GameObject("Pistol").transform;
            pistol.SetParent(arm, false);
            pistol.localPosition = new Vector3(0.38f, 0f, 0f);
            NeonDraw.Line(pistol, "Gun", NeonDraw.Hdr(new Color(1f, 0.35f, 0.3f), 1.8f), 0.07f, false, new[] { Vector3.zero, new Vector3(0.22f, 0f), new Vector3(0.22f, 0.04f) }, 18);
            NeonDraw.Line(pistol, "Grip", NeonDraw.Hdr(new Color(1f, 0.35f, 0.3f), 1.5f), 0.06f, false, new[] { new Vector3(0.02f, 0f), new Vector3(0f, -0.12f) }, 18);
            gameObject.AddComponent<Bob>();
        }

        void Update()
        {
            // the arm rests pointing down-forward and snaps up to the sky for a shot, then eases back
            raise = Mathf.MoveTowards(raise, 0f, Time.deltaTime * 1.2f);
            if (arm != null) arm.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-35f, 70f, Mathf.Clamp01(raise * 1.6f)));
        }

        /// <summary>The station drifts up and down a little.</summary>
        class Bob : MonoBehaviour
        {
            Vector3 home; float t;
            void Start() { home = transform.position; }
            void Update() { t += Time.deltaTime; transform.position = home + new Vector3(0f, Mathf.Sin(t * 1.3f) * 0.08f, 0f); }
        }
    }

    /// <summary>The signal flare: shoots up, glows red, falls away and fades.</summary>
    public class Flare : MonoBehaviour
    {
        Vector3 vel; float life = 1.6f;
        SpriteRenderer dot;

        public static void Launch(Transform parent, Vector3 from)
        {
            var go = new GameObject("Flare");
            go.transform.SetParent(parent, true);
            go.transform.position = from;
            var f = go.AddComponent<Flare>();
            f.vel = new Vector3(Random.Range(0.6f, 1.4f), 7f, 0f);
            f.dot = NeonDraw.Fill(go.transform, "Dot", Vector2.zero, new Vector2(0.18f, 0.18f), NeonDraw.Hdr(new Color(1f, 0.3f, 0.25f), 3f), 19);
            var trail = Particles.DarkFlames(go.transform, Vector3.zero, 40f, new Vector3(0.05f, 0.05f, 0.01f), 0.4f, 0.1f, 18);
            var m = trail.main; m.startColor = new Color(1f, 0.45f, 0.3f, 0.8f);
        }

        void Update()
        {
            vel += Vector3.down * 6f * Time.deltaTime;
            transform.position += vel * Time.deltaTime;
            life -= Time.deltaTime;
            if (dot != null) { var c = dot.color; c.a = Mathf.Clamp01(life); dot.color = c; }
            if (life <= 0f) Destroy(gameObject);
        }
    }
}
