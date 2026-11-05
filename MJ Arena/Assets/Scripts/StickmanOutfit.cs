using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// Draws an outfit (hat, top, pants, gloves, shoes) and the trail on a StickmanVisual. Sits on the same
    /// GameObject and runs after it, so the clothes follow this frame's pose.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class StickmanOutfit : MonoBehaviour
    {
        /// <summary>What this stickman wears. Your own runner (and the customize preview) follow your saved outfit.</summary>
        public Look look;
        /// <summary>Always wear your saved outfit (the customize preview has no runner to ask).</summary>
        public bool useMine;
        /// <summary>Last ranked season's champion: wears the CHAMPION trail instead of their own (BACKLOG 15).</summary>
        public bool champion;

        StickmanVisual visual;
        RunnerController runner;
        Transform root;
        readonly List<LineRenderer> lines = new List<LineRenderer>();
        readonly List<Color> lineColors = new List<Color>();
        readonly StrokeList strokes = new StrokeList();
        readonly Dictionary<int, Vector3[]> buffers = new Dictionary<int, Vector3[]>();

        TrailRenderer trail;
        int trailStyle = -1;
        float trailAlpha = -1f;
        Vector3 lastPos;
        static readonly Vector2 TrailFrom = new Vector2(-0.05f, 0.05f);

        void Awake()
        {
            visual = GetComponent<StickmanVisual>();
            runner = GetComponentInParent<RunnerController>();
            // a runner cloned at runtime (bots) copies this one's lines: drop them and draw our own
            var old = transform.Find("Outfit");
            if (old != null) { old.SetParent(null); Destroy(old.gameObject); }
            root = new GameObject("Outfit").transform;
            root.SetParent(transform, false);
            var trailGo = new GameObject("Trail");
            trailGo.transform.SetParent(root, false);
            trailGo.transform.localPosition = TrailFrom;
            trail = trailGo.AddComponent<TrailRenderer>();
            trail.minVertexDistance = 0.08f;
            trail.numCapVertices = 2;
            trail.sortingOrder = 17;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.enabled = false;
        }

        void OnEnable()
        {
            lastPos = transform.position;
            if (trail != null) trail.Clear();
        }

        /// <summary>Forget the trail behind (after a jump in position, so it doesn't draw a long streak).</summary>
        public void ClearTrail()
        {
            if (trail != null) trail.Clear();
            lastPos = transform.position;
        }

        void LateUpdate()
        {
            if (useMine || (runner != null && runner.isLocalPlayer)) { look = Cosmetics.Mine; champion = Ranked.Champion; }
            bool show = visual != null && !visual.IsShattered && !visual.IsFrog && !visual.Hidden;   // a frog wears nothing

            if (visual != null)
            {
                visual.HideLegs = OutfitShapes.HidesLegs(look);
                visual.HoldBook = Cosmetics.IsDarkMage(CosmeticSlot.Gloves, look[CosmeticSlot.Gloves]);
            }
            strokes.Clear();
            if (show) OutfitShapes.Draw(strokes, look, visual.Pose, Time.time, true);
            DrawStrokes();
            UpdateTrail(show);
            UpdateDarkFlames(show && !champion && Cosmetics.IsDarkMage(CosmeticSlot.Trail, look[CosmeticSlot.Trail]));
            UpdateSpears(show && !champion && Cosmetics.IsSpartan(CosmeticSlot.Trail, look[CosmeticSlot.Trail]));
            UpdateCrowns(show && champion);
        }

        // ---------- DARK MAGE trail: black flames with a blue rim rising off the whole body (a particle system) ----------

        // The look of before (dark flames rising off the whole body, left behind as the runner runs on), but it
        // grows with speed: the faster, the more flames, the bigger they are and the higher they rise.
        ParticleSystem darkFire;
        const float PreviewSpeed = 15f;   // the customize preview runs slower than a race: show a fast one

        void UpdateDarkFlames(bool on)
        {
            if (!on && darkFire == null) return;
            if (darkFire == null) darkFire = MakeDarkFire();
            var emission = darkFire.emission;
            emission.enabled = on;
            if (on && !darkFire.isPlaying) darkFire.Play();
            if (!on) return;

            float k = Mathf.InverseLerp(5f, 20f, useMine ? PreviewSpeed : (visual != null ? visual.Speed : 0f));
            emission.rateOverTime = Mathf.Lerp(30f, 100f, k) * Particles.Density;
            var main = darkFire.main;
            float size = Mathf.Lerp(0.3f, 0.6f, k);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.55f, size);
            var vel = darkFire.velocityOverLifetime;
            float rise = Mathf.Lerp(1.2f, 2.8f, k);
            vel.y = new ParticleSystem.MinMaxCurve(rise * 0.5f, rise);
        }

        // ---------- SPARTAN trail: flaming spears flying back from chest height ----------

        ParticleSystem spears;

        void UpdateSpears(bool on)
        {
            if (!on && spears == null) return;
            if (spears == null)
            {
                spears = Particles.SpartanSpears(root, new Vector3(-0.2f, 0.25f, 0f), 16 + (visual != null ? visual.SortingOffset : 0));
            }
            var em = spears.emission;
            em.enabled = on;
            if (on && !spears.isPlaying) spears.Play();
            if (!on) return;
            // faster = more spears, longer and brighter, spread a little up and down
            float k = Mathf.InverseLerp(5f, 20f, useMine ? PreviewSpeed : (visual != null ? visual.Speed : 0f));
            em.rateOverTime = Mathf.Lerp(4f, 10f, k) * Particles.Density;
            var main = spears.main;
            main.startSizeX = new ParticleSystem.MinMaxCurve(Mathf.Lerp(0.6f, 1.2f, k), Mathf.Lerp(0.75f, 1.4f, k));
            float a = visual != null ? visual.alpha : 1f;
            main.startColor = new Color(1f, 1f, 1f, a * Mathf.Lerp(0.7f, 1f, k));
            var shape = spears.shape;
            shape.scale = new Vector3(0.1f, Mathf.Lerp(0.3f, 0.7f, k), 0.01f);
        }

        ParticleSystem MakeDarkFire()
        {
            // from the whole body, feet to head; the flames stay where they rose while the runner runs on
            var ps = Particles.DarkFlames(root, new Vector3(0f, -0.1f, 0f), 50f, new Vector3(0.45f, 1.7f, 0.01f), 1.8f, 0.4f,
                                          16 + (visual != null ? visual.SortingOffset : 0));
            var main = ps.main;
            main.startColor = new Color(1f, 1f, 1f, visual != null ? visual.alpha : 1f);   // see-through on ghosts
            main.maxParticles = 300;   // fast runners give off a lot
            return ps;
        }

        void DrawStrokes()
        {
            float glow = visual != null ? visual.glow * 0.75f : 1.8f, alpha = visual != null ? visual.alpha : 1f;
            int sortBase = 20 + (visual != null ? visual.SortingOffset : 0);
            var pts = strokes.points;
            for (int i = 0; i < strokes.strokes.Count; i++)
            {
                var st = strokes.strokes[i];
                Color col = NeonDraw.Hdr(st.color, glow, alpha);
                LineRenderer lr;
                if (i < lines.Count) lr = lines[i];
                else
                {
                    lr = NeonDraw.Line(root, "Item", col, st.width, st.loop, new Vector3[2], sortBase);
                    lr.numCapVertices = 2;
                    lines.Add(lr);
                    lineColors.Add(col);
                }
                if (!lr.enabled) lr.enabled = true;
                if (lineColors[i] != col) { lr.sharedMaterial = NeonDraw.GetMaterial(col); lineColors[i] = col; }
                lr.widthMultiplier = st.width;
                lr.loop = st.loop;
                lr.sortingOrder = sortBase + st.layer;
                // later strokes a hair closer to the camera, so a stripe drawn over a leg stays on top
                float z = -0.01f - i * 0.0005f;
                var buf = Buffer(st.count);
                for (int k = 0; k < st.count; k++) { var v = pts[st.start + k]; buf[k] = new Vector3(v.x, v.y, z); }
                if (lr.positionCount != st.count) lr.positionCount = st.count;
                lr.SetPositions(buf);
            }
            for (int i = strokes.strokes.Count; i < lines.Count; i++) if (lines[i].enabled) lines[i].enabled = false;
        }

        // ---------- CHAMPION trail: a gold chain of little glowing crowns, fading through the UNIQUE colours ----------

        const int ChampionStyle = 1000;
        const float CrownEvery = 0.12f, CrownLife = 0.9f;
        readonly List<LineRenderer> crowns = new List<LineRenderer>();
        readonly List<float> crownBorn = new List<float>();
        float nextCrown;
        static readonly Vector3[] CrownShape =
        {
            new Vector3(-0.2f, -0.12f), new Vector3(-0.2f, 0.12f), new Vector3(-0.1f, 0f), new Vector3(0f, 0.17f),
            new Vector3(0.1f, 0f), new Vector3(0.2f, 0.12f), new Vector3(0.2f, -0.12f),
        };

        void ChampionTrail()
        {
            float alpha = visual != null ? visual.alpha : 1f;
            if (trailStyle != ChampionStyle)
            {
                trailStyle = ChampionStyle;
                trail.enabled = true;
                trail.time = 0.55f;
                trail.widthCurve = AnimationCurve.Linear(0f, 0.1f, 1f, 0.02f);
                trail.widthMultiplier = 1f;
                trail.sharedMaterial = NeonDraw.GetMaterial(NeonDraw.Hdr(Color.white, 2.4f));
                trail.Clear();
            }
            // gold at the runner, through the UNIQUE colours further back
            float t = Time.time;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.85f, 0.3f), 0f), new GradientColorKey(Rarities.ColorOf(Rarity.Unique, t), 0.5f), new GradientColorKey(Rarities.ColorOf(Rarity.Unique, t + 2f), 1f) },
                      new[] { new GradientAlphaKey(alpha, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = g;
            if ((transform.position - lastPos).sqrMagnitude > 9f) trail.Clear();
            lastPos = transform.position;
            trail.transform.localPosition = TrailFrom;
        }

        /// <summary>Little crowns left behind the champion every few metres; each glows, shrinks and fades.</summary>
        void UpdateCrowns(bool on)
        {
            float now = Time.time;
            float alpha = visual != null ? visual.alpha : 1f;
            if (on && now >= nextCrown)
            {
                nextCrown = now + CrownEvery;
                LineRenderer lr = null;
                int slot = -1;
                for (int i = 0; i < crowns.Count; i++) if (now - crownBorn[i] > CrownLife) { slot = i; break; }
                if (slot < 0)
                {
                    lr = NeonDraw.Line(null, "Crown", Color.white, 0.045f, true, CrownShape, 16 + (visual != null ? visual.SortingOffset : 0));
                    lr.useWorldSpace = false;
                    crowns.Add(lr);
                    crownBorn.Add(now);
                    slot = crowns.Count - 1;
                }
                lr = crowns[slot];
                crownBorn[slot] = now;
                lr.transform.position = trail.transform.position + new Vector3(0f, Mathf.Sin(now * 9f) * 0.08f, 0f);
                lr.enabled = true;
            }
            for (int i = 0; i < crowns.Count; i++)
            {
                var lr = crowns[i];
                if (lr == null) continue;
                float age = (now - crownBorn[i]) / CrownLife;
                if (age >= 1f || !on && age >= 1f) { if (lr.enabled) lr.enabled = false; continue; }
                float k = 1f - age;
                lr.transform.localScale = Vector3.one * Mathf.Lerp(0.5f, 1.2f, k);
                var c = Color.Lerp(Rarities.ColorOf(Rarity.Unique, now + i * 0.3f), new Color(1f, 0.85f, 0.3f), k);
                // one shared glowing white material; the colour rides on the vertex colours (no material per colour)
                lr.sharedMaterial = NeonDraw.GetMaterial(NeonDraw.Hdr(Color.white, 2.2f));
                c.a = alpha * k;
                lr.startColor = c;
                lr.endColor = c;
            }
        }

        void OnDestroy()
        {
            foreach (var lr in crowns) if (lr != null) Destroy(lr.gameObject);
        }

        Vector3[] Buffer(int n)
        {
            Vector3[] b;
            if (!buffers.TryGetValue(n, out b)) { b = new Vector3[n]; buffers[n] = b; }
            return b;
        }

        void UpdateTrail(bool show)
        {
            if (champion && show) { ChampionTrail(); return; }
            if (trailStyle == ChampionStyle) trailStyle = -2;   // back to the own trail: set it up again
            int style = show ? look[CosmeticSlot.Trail] : 0;
            float alpha = visual != null ? visual.alpha : 1f;
            if (style != trailStyle || !Mathf.Approximately(alpha, trailAlpha))
            {
                trailStyle = style;
                trailAlpha = alpha;
                OutfitShapes.SetupTrail(trail, style, alpha);
                trail.Clear();
            }
            if (style == 0) return;
            // a jump in position (teleport, second life, a new run) would draw a long streak
            if ((transform.position - lastPos).sqrMagnitude > 9f) trail.Clear();
            lastPos = transform.position;
            trail.transform.localPosition = TrailFrom + OutfitShapes.TrailWiggle(style, Time.time);
        }
    }
}
