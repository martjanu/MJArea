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
            if (useMine || (runner != null && runner.isLocalPlayer)) look = Cosmetics.Mine;
            bool show = visual != null && !visual.IsShattered && !visual.IsFrog;   // a frog wears nothing

            if (visual != null) visual.HideLegs = OutfitShapes.HidesLegs(look);
            strokes.Clear();
            if (show) OutfitShapes.Draw(strokes, look, visual.Pose, Time.time, true);
            DrawStrokes();
            UpdateTrail(show);
            UpdateDarkFlames(show && Cosmetics.IsDarkMage(CosmeticSlot.Trail, look[CosmeticSlot.Trail]));
            UpdateSpears(show && Cosmetics.IsSpartan(CosmeticSlot.Trail, look[CosmeticSlot.Trail]));
        }

        // ---------- DARK MAGE trail: black flames with a blue rim rising off the whole body (a particle system) ----------

        // The faster the runner, the more flames and the taller the fire: a flame triangle, tall at the body
        // (about the runner's height at top speed), narrowing to a point at the far end; slow = a short low wedge.
        // The flames stay where they rose, so the faster you run, the longer it gets as well.
        ParticleSystem darkFire;
        ParticleSystem.Particle[] fireBuf;
        const float FeetY = StickmanVisual.HipY - StickmanVisual.Thigh - StickmanVisual.Shin;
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
            float h = Mathf.Lerp(0.5f, 1.8f, k);
            emission.rateOverTime = Mathf.Lerp(20f, 90f, k) * Particles.Density;
            var shape = darkFire.shape;
            shape.scale = new Vector3(0.4f, h, 0.01f);
            shape.position = new Vector3(0f, FeetY + 0.1f + h * 0.5f, 0f);   // from the feet up (the system sits at y -0.1)
            var main = darkFire.main;
            main.startSize = new ParticleSystem.MinMaxCurve(Mathf.Lerp(0.25f, 0.45f, k) * 0.55f, Mathf.Lerp(0.25f, 0.45f, k));

            // each flame drifts in towards the middle line as it ages: the fire narrows to a point
            int n = darkFire.particleCount;
            if (n == 0) return;
            if (fireBuf == null || fireBuf.Length < darkFire.main.maxParticles) fireBuf = new ParticleSystem.Particle[darkFire.main.maxParticles];
            n = darkFire.GetParticles(fireBuf);
            float mid = root.position.y + FeetY + h * 0.4f, dt = Time.deltaTime;
            for (int i = 0; i < n; i++)
            {
                float life = fireBuf[i].startLifetime, left = fireBuf[i].remainingLifetime;
                if (life <= 0f || left <= 0f) continue;
                float ratio = left / Mathf.Min(life, left + dt);   // spread shrinks linearly to nothing at the end of its life
                var pos = fireBuf[i].position;
                pos.y = mid + (pos.y - mid) * ratio;
                fireBuf[i].position = pos;
            }
            darkFire.SetParticles(fireBuf, n);
        }

        // ---------- SPARTAN trail: flaming spears flying back from chest height ----------

        ParticleSystem spears;

        void UpdateSpears(bool on)
        {
            if (!on && spears == null) return;
            if (spears == null)
            {
                spears = Particles.SpartanSpears(root, new Vector3(-0.2f, 0.25f, 0f), 16 + (visual != null ? visual.SortingOffset : 0));
                var main = spears.main;
                main.startColor = new Color(1f, 1f, 1f, visual != null ? visual.alpha : 1f);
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
            main.maxParticles = 160;
            var vel = ps.velocityOverLifetime;   // only a little lift, so the triangle keeps its shape
            vel.y = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
            var noise = ps.noise;
            noise.strength = 0.25f;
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

        Vector3[] Buffer(int n)
        {
            Vector3[] b;
            if (!buffers.TryGetValue(n, out b)) { b = new Vector3[n]; buffers[n] = b; }
            return b;
        }

        void UpdateTrail(bool show)
        {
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
