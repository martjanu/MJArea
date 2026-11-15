using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// SPARTA's tension (docs/design/SPARTA_MAP_SPEC.md section 5): stay on the GROUND (the road) 8 s in a row and the Persian
    /// cavalry comes - a horn, dust at the left edge and a low shake for 3 s, then the riders gallop in, a little faster
    /// than you. Get onto anything above the road (a phalanx block, a Phocian wall) and they crash into the shield wall
    /// and break off; caught = trampled (a shield breaks, second life as usual, else a crash). Each runner run on this
    /// machine has its own riders; you see only yours (and the ones of the runner you spectate). Lightning stuns your
    /// riders 1.5 s, soap on the road makes the horses slip back 6 m. Never within ~3 s of the finale straight.
    /// </summary>
    public class SpartaCavalry : MonoBehaviour
    {
        public const float GroundLimit = 8f, Warning = 3f, StartBehind = 12f, Gain = 2.2f, Reach = 1.3f, ZapStun = 1.5f, SoapBack = 6f;
        public LevelGenerator level;
        /// <summary>Tests: chases started / escaped / caught.</summary>
        public static int Started, Escaped, Caught;
        /// <summary>Tests switch it off.</summary>
        public static bool Enabled = true;

        class Track
        {
            public RunnerController r;
            public float onGround, warnUntil, px, stunUntil, nextHoof, lastX;
            public int phase;   // 0 = on the road, counting; 1 = the warning; 2 = galloping in
            public Transform riders, dust;
        }
        readonly Dictionary<RunnerController, Track> tracks = new Dictionary<RunnerController, Track>();
        RunnerController[] runners = new RunnerController[0];
        float nextLook;

        void Awake() { RunnerController.LightningCast += OnLightning; }
        void OnDestroy() { RunnerController.LightningCast -= OnLightning; foreach (var t in tracks.Values) Hide(t); }

        void OnLightning(RunnerController caster)
        {
            Track t;
            if (tracks.TryGetValue(caster, out t) && t.phase == 2) t.stunUntil = Time.time + ZapStun;
        }

        float RoadTop { get { return level.baseGroundY; } }

        void FixedUpdate()
        {
            if (level == null || !Enabled) return;
            if (Time.time >= nextLook) { nextLook = Time.time + 0.5f; runners = FindObjectsByType<RunnerController>(FindObjectsSortMode.None); }
            float dt = Time.fixedDeltaTime, now = Time.time;
            foreach (var r in runners)
            {
                if (r == null || r.level != level) continue;
                Track t;
                if (!tracks.TryGetValue(r, out t)) { t = new Track { r = r }; tracks[r] = t; }
                Vector3 p = r.transform.position;
                float d = level.DistanceOf(p.x), v = level.SpeedAt(d);
                // not running, or near the finale straight: nothing comes
                // (nor in the first 150 m: the start line and the first stretch are all road)
                if (!r.IsRunning || r.IsDead || r.IsHidden || d < 150f || d >= level.FlatFromDistance - v * 3f - 10f) { Reset(t); continue; }
                // up on anything over the road (a block, a wall): safe - and riders already galloping crash into the shields
                var g = r.GroundCollider;
                bool up = r.IsGrounded && g != null && g.name != "Ground" && p.y - RoadTop > 1.2f;
                if (up)
                {
                    if (t.phase == 2) { Escaped++; Crash(t); }
                    Reset(t);
                    continue;
                }
                if (t.phase == 0)
                {
                    t.onGround += dt;
                    if (t.onGround >= GroundLimit)
                    {
                        t.phase = 1; t.warnUntil = now + Warning; Started++;
                        if (r.isLocalPlayer) { SpartaSound.Play(Sfx.PassHorn, Sfx.SpFanfare, 0.7f, 0.6f); CameraFollow.Shake(0.08f, Warning); }
                    }
                    continue;
                }
                if (t.phase == 1)
                {
                    if (now >= t.warnUntil) { t.phase = 2; t.px = p.x - StartBehind; t.lastX = p.x; }
                    continue;
                }
                // galloping in: sent back (second life) = they drop back as far
                if (p.x < t.lastX - 2f) t.px = Mathf.Min(t.px - (t.lastX - p.x), p.x - StartBehind);
                t.lastX = p.x;
                if (now >= t.stunUntil)
                {
                    float prev = t.px;
                    t.px += (v + Gain * (1f + d / 2000f)) * dt;
                    foreach (var s in Soap.All)
                        if (s != null && s.Landed && !s.Used && s.X > prev && s.X <= t.px) { Soap.Remove(s.Id); t.px -= SoapBack; break; }
                }
                if (t.px + Reach >= p.x - 0.3f && p.y - RoadTop < 2.5f)
                {
                    Caught++;
                    bool shield = r.HasShield;
                    r.CaughtBy("trampled", false);
                    if (shield) t.px = p.x - StartBehind; else Reset(t);
                }
                if (r.isLocalPlayer && now >= t.nextHoof) { t.nextHoof = now + 0.35f; SpartaSound.Play(Sfx.PassHooves, Sfx.SpImpact, 0.4f, 0.6f); }
            }
        }

        void Reset(Track t) { t.phase = 0; t.onGround = 0f; Hide(t); }

        void Crash(Track t)
        {
            if (t.riders != null) Particles.Burst(t.riders.position + new Vector3(1f, 1f, 0f), SpartaLook.Bronze, 30, 6f, 0.3f, 0.6f, Particles.Tex.Spark);
            if (t.r != null && t.r.isLocalPlayer) AudioManager.Play(Sfx.SpClang, 0.9f, 0.8f);
        }

        void Hide(Track t)
        {
            if (t.riders != null) { Destroy(t.riders.gameObject); t.riders = null; }
            if (t.dust != null) { Destroy(t.dust.gameObject); t.dust = null; }
        }

        void Update()
        {
            var cam = Camera.main;
            foreach (var t in tracks.Values)
            {
                bool shown = t.r != null && CastleChase.Shown(t.r);
                if (!shown || t.phase == 0) { Hide(t); continue; }
                // the warning: a dust cloud rising at the left edge of the screen
                if (t.phase >= 1 && cam != null)
                {
                    if (t.dust == null) t.dust = MakeDust(transform);
                    float half = cam.orthographicSize * cam.aspect;
                    float x = t.phase == 2 ? t.px - 3f : cam.transform.position.x - half + 1f;
                    t.dust.position = new Vector3(x, RoadTop, 0f);
                }
                if (t.phase == 2)
                {
                    if (t.riders == null) t.riders = MakeRiders(transform);
                    float gallop = Mathf.Abs(Mathf.Sin(Time.time * 9f)) * 0.15f;
                    t.riders.position = new Vector3(t.px, RoadTop + gallop, 0f);
                }
            }
        }

        static Transform MakeDust(Transform parent)
        {
            var go = new GameObject("CavalryDust");
            go.transform.SetParent(parent, false);
            var ps = Particles.DarkFlames(go.transform, new Vector3(0f, 1.2f, 0f), 30f, new Vector3(2.5f, 2.4f, 0.01f), 1.4f, 0.8f, 18);
            var main = ps.main;
            main.startColor = new Color(0.55f, 0.42f, 0.3f, 0.55f);
            return go.transform;
        }

        /// <summary>Three Persian riders: horse silhouettes with a rider and a spear, dark with a red-hot spear tip.</summary>
        static Transform MakeRiders(Transform parent)
        {
            var go = new GameObject("Cavalry");
            go.transform.SetParent(parent, false);
            Color dark = NeonDraw.Hdr(SpartaLook.Stone, 1.1f), tip = NeonDraw.Hdr(SpartaLook.Hazard, 2.4f);
            for (int i = 0; i < 3; i++)
            {
                float x0 = -i * 2.6f, s = 1f - i * 0.08f;
                var t = go.transform;
                // horse: body, neck + head, four legs
                NeonDraw.Line(t, "Horse", dark, 0.12f, false, new[]
                {
                    new Vector3(x0 - 1.1f * s, 1.3f * s), new Vector3(x0 + 0.6f * s, 1.35f * s), new Vector3(x0 + 1.1f * s, 2.1f * s), new Vector3(x0 + 1.5f * s, 1.9f * s),
                }, 20);
                NeonDraw.Line(t, "Legs", dark, 0.08f, false, new[] { new Vector3(x0 - 0.9f * s, 1.3f * s), new Vector3(x0 - 1.2f * s, 0f) }, 20);
                NeonDraw.Line(t, "Legs", dark, 0.08f, false, new[] { new Vector3(x0 - 0.7f * s, 1.3f * s), new Vector3(x0 - 0.3f * s, 0f) }, 20);
                NeonDraw.Line(t, "Legs", dark, 0.08f, false, new[] { new Vector3(x0 + 0.4f * s, 1.3f * s), new Vector3(x0 + 0.1f * s, 0f) }, 20);
                NeonDraw.Line(t, "Legs", dark, 0.08f, false, new[] { new Vector3(x0 + 0.6f * s, 1.3f * s), new Vector3(x0 + 0.9f * s, 0f) }, 20);
                // rider and spear
                NeonDraw.Line(t, "Rider", dark, 0.1f, false, new[] { new Vector3(x0, 1.4f * s), new Vector3(x0 + 0.1f * s, 2.4f * s) }, 21);
                NeonDraw.Line(t, "Head", dark, 0.08f, true, SpartaLook.Circle(new Vector2(x0 + 0.12f * s, 2.6f * s), 0.18f * s, 8), 21);
                NeonDraw.Line(t, "Spear", dark, 0.05f, false, new[] { new Vector3(x0 - 0.6f * s, 2.0f * s), new Vector3(x0 + 2.0f * s, 2.6f * s) }, 21);
                NeonDraw.Line(t, "Tip", tip, 0.08f, false, new[] { new Vector3(x0 + 1.8f * s, 2.55f * s), new Vector3(x0 + 2.1f * s, 2.62f * s) }, 22);
            }
            return go.transform;
        }
    }

    /// <summary>
    /// SPARTA's finale (section 6): at 2050 m a war horn, and Xerxes' golden throne comes after every runner (each their
    /// own) - carried by bearers, Immortals beside it - slower than you at first, faster and faster towards the line.
    /// Caught = the Immortals cut you down (a shield breaks and throws it back 15 m, second life as usual). Lightning
    /// stuns it 1.5 s, soap on the road tips it (back 10 m). It stops at the line.
    /// </summary>
    public class XerxesThrone : MonoBehaviour
    {
        public const float StartBehind = 30f, SlowAtFirst = -2f, FastAtEnd = 5f, Reach = 1.6f, ZapStun = 1.5f, SoapBack = 10f, ShieldBack = 15f;
        public float startX, finishX, roadTop;
        public LevelGenerator level;
        public static int Caught;

        class Pursuit { public RunnerController r; public float px, stunUntil, lastX, nextBeat; public Transform obj; public bool done; }
        readonly List<Pursuit> pursuits = new List<Pursuit>();
        readonly HashSet<RunnerController> woken = new HashSet<RunnerController>();

        void Awake() { RunnerController.LightningCast += OnLightning; }
        void OnDestroy() { RunnerController.LightningCast -= OnLightning; }

        void OnLightning(RunnerController caster)
        {
            foreach (var p in pursuits)
                if (p.r == caster && !p.done)
                {
                    p.stunUntil = Time.time + ZapStun;
                    if (p.obj != null) LightningFx.Strike(p.obj.position + new Vector3(0f, 2f, 0f), caster.Outfit != null ? caster.Outfit.look[CosmeticSlot.Lightning] : 0);
                }
        }

        void FixedUpdate()
        {
            if (level == null) return;
            foreach (var r in FindObjectsByType<RunnerController>(FindObjectsSortMode.None))
                if (r != null && r.level == level && !woken.Contains(r) && r.IsRunning && !r.IsDead && r.transform.position.x > startX)
                {
                    woken.Add(r);
                    pursuits.Add(new Pursuit { r = r, px = r.transform.position.x - StartBehind, lastX = r.transform.position.x });
                    if (r.isLocalPlayer) { SpartaSound.Play(Sfx.PassWarHorn, Sfx.SpFanfare, 0.9f, 0.5f); CameraFollow.Shake(0.15f, 0.8f); }
                }
            float dt = Time.fixedDeltaTime, now = Time.time;
            foreach (var p in pursuits)
            {
                if (p.done) continue;
                var r = p.r;
                if (r == null || r.Finished || !r.IsRunning || r.IsDead || p.px > finishX) { End(p); continue; }
                float x = r.transform.position.x;
                if (x < p.lastX - 2f) p.px = Mathf.Min(p.px - (p.lastX - x), x - ShieldBack);
                p.lastX = x;
                if (now >= p.stunUntil)
                {
                    float k = Mathf.Clamp01((x - startX) / Mathf.Max(1f, finishX - startX)), prev = p.px;
                    p.px += (level.SpeedAt(level.DistanceOf(x)) + Mathf.Lerp(SlowAtFirst, FastAtEnd, k)) * dt;
                    foreach (var s in Soap.All)
                        if (s != null && s.Landed && !s.Used && s.X > prev && s.X <= p.px) { Soap.Remove(s.Id); p.px -= SoapBack; break; }
                }
                if (p.px + Reach >= x - 0.3f)
                {
                    Caught++;
                    bool shield = r.HasShield;
                    r.CaughtBy("throne", false);
                    if (shield) p.px = x - ShieldBack; else End(p);
                }
                if (r.isLocalPlayer && x - p.px < 40f && now >= p.nextBeat) { p.nextBeat = now + SpartaLook.Beat * 2f; AudioManager.Play(Sfx.SpImpact, 0.3f, 0.5f); }
            }
        }

        void End(Pursuit p)
        {
            p.done = true;
            if (p.obj != null) { Particles.Burst(p.obj.position + new Vector3(0f, 2f, 0f), SpartaLook.Gold, 30, 6f, 0.3f, 0.7f, Particles.Tex.Spark); Destroy(p.obj.gameObject); p.obj = null; }
        }

        void Update()
        {
            foreach (var p in pursuits)
            {
                if (p.done) continue;
                bool want = CastleChase.Shown(p.r);
                if (want && p.obj == null) p.obj = MakeThrone(transform);
                else if (!want && p.obj != null) { Destroy(p.obj.gameObject); p.obj = null; }
                if (p.obj == null) continue;
                float sway = Mathf.Sin(Time.time * 6f) * 0.08f;
                p.obj.position = new Vector3(p.px, roadTop + sway, 0f);
            }
        }

        /// <summary>The throne on its litter: a gold seat with Xerxes, eight bearers, Immortals with gold masks either side.</summary>
        static Transform MakeThrone(Transform parent)
        {
            var go = new GameObject("XerxesThrone");
            go.transform.SetParent(parent, false);
            var t = go.transform;
            Color gold = NeonDraw.Hdr(SpartaLook.Gold, 2.2f), dark = NeonDraw.Hdr(SpartaLook.Stone, 1f);
            // bearers under the litter poles
            for (int i = 0; i < 4; i++) SpartaLook.Hoplite(t, new Vector2(-1.8f + i * 1.2f, 0f), 1.7f, 19, false);
            NeonDraw.Line(t, "Poles", gold, 0.1f, false, new[] { new Vector3(-2.6f, 1.6f), new Vector3(2.6f, 1.6f) }, 20);
            // the litter and the throne
            NeonDraw.Fill(t, "Litter", new Vector2(0f, 1.9f), new Vector2(4.2f, 0.5f), new Color(0.25f, 0.18f, 0.06f, 0.95f), 19);
            NeonDraw.Line(t, "LitterEdge", gold, 0.07f, true, NeonDraw.RectPoints(new Vector2(0f, 1.9f), new Vector2(4.2f, 0.5f)), 20);
            NeonDraw.Line(t, "Throne", gold, 0.1f, false, new[] { new Vector3(-0.8f, 2.15f), new Vector3(-0.8f, 4.2f), new Vector3(-0.4f, 4.5f), new Vector3(-0.4f, 2.9f), new Vector3(0.6f, 2.9f), new Vector3(0.6f, 2.15f) }, 20);
            // Xerxes seated: a tall crown, a robe
            NeonDraw.Line(t, "Xerxes", gold, 0.09f, false, new[] { new Vector3(0f, 2.9f), new Vector3(0f, 3.8f) }, 21);
            NeonDraw.Line(t, "Head", gold, 0.07f, true, SpartaLook.Circle(new Vector2(0f, 4.05f), 0.22f, 10), 21);
            NeonDraw.Line(t, "Crown", gold, 0.07f, false, new[] { new Vector3(-0.2f, 4.25f), new Vector3(-0.15f, 4.55f), new Vector3(0f, 4.35f), new Vector3(0.15f, 4.55f), new Vector3(0.2f, 4.25f) }, 21);
            NeonDraw.Line(t, "Arm", gold, 0.07f, false, new[] { new Vector3(0f, 3.6f), new Vector3(0.6f, 3.3f), new Vector3(1f, 3.6f) }, 21);
            // Immortals beside it, gold masks
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? -3.4f : 3.3f;
                NeonDraw.Line(t, "Immortal", dark, 0.09f, false, new[] { new Vector3(x - 0.2f, 0f), new Vector3(x, 0.9f), new Vector3(x + 0.2f, 0f) }, 20);
                NeonDraw.Line(t, "Immortal", dark, 0.1f, false, new[] { new Vector3(x, 0.9f), new Vector3(x, 1.6f) }, 20);
                NeonDraw.Line(t, "Mask", gold, 0.07f, true, SpartaLook.Circle(new Vector2(x, 1.8f), 0.18f, 8), 21);
                NeonDraw.Line(t, "Sword", NeonDraw.Hdr(SpartaLook.HazardEdge, 1.8f), 0.05f, false, new[] { new Vector3(x, 1.3f), new Vector3(x + 0.9f, 1.9f) }, 21);
            }
            var glow = Particles.DarkFlames(t, new Vector3(0f, 2.5f, 0f), 12f, new Vector3(3.5f, 2f, 0.01f), 0.8f, 0.4f, 18);
            var m = glow.main; m.startColor = new Color(1f, 0.78f, 0.35f, 0.4f);
            return t;
        }
    }
}
