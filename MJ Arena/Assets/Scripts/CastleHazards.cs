using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    // =====================================================================
    // DARK MAGE CASTLE "more action" (CASTLE_ACTION_PLAN.md) - for now built only in PRACTICE on the castle
    // (LevelGenerator.CastleAction.cs). Every moving hazard follows RunClock, so its timing is the same for
    // everyone, and kills on a hit like any hazard (shield / second life as usual).
    // =====================================================================

    /// <summary>A moving hazard whose timing follows RunClock: bots look ahead with it (BotBrain.DodgeTimed).</summary>
    public interface ITimedHazard
    {
        /// <summary>Would it hit this body (world rect) at this RunClock time?</summary>
        bool Hits(Rect body, float clock);
        float FromX { get; }
        float ToX { get; }
        float FloorY { get; }
    }

    public static class TimedHazards
    {
        public static readonly List<ITimedHazard> All = new List<ITimedHazard>();

        public static bool CircleHits(Rect r, Vector2 c, float rad)
        {
            float dx = c.x - Mathf.Clamp(c.x, r.xMin, r.xMax), dy = c.y - Mathf.Clamp(c.y, r.yMin, r.yMax);
            return dx * dx + dy * dy < rad * rad;
        }
    }

    /// <summary>A big axe on a long arm, swinging from the ceiling, its blade sweeping just over your head: jump at the
    /// wrong moment and it gets you.</summary>
    public class SwingAxe : MonoBehaviour, ITimedHazard
    {
        public float amplitude = 55f, period = 2.2f, phase, armLength = 4.3f, floorY;
        Transform arm;
        void Awake() { arm = transform.Find("Arm"); TimedHazards.All.Add(this); }
        void OnDestroy() { TimedHazards.All.Remove(this); }
        float Angle(float clock) { return Mathf.Sin((clock / period + phase) * Mathf.PI * 2f) * amplitude; }
        void Update()
        {
            if (arm == null) return;
            arm.localRotation = Quaternion.Euler(0f, 0f, Angle(RunClock.Now));
        }

        public bool Hits(Rect body, float clock)
        {
            float a = Angle(clock) * Mathf.Deg2Rad, l = armLength + 0.3f;
            Vector2 blade = (Vector2)transform.position + new Vector2(Mathf.Sin(a) * l, -Mathf.Cos(a) * l);
            return TimedHazards.CircleHits(body, blade, 0.75f);   // (about its hit box)
        }
        public float FromX { get { return transform.position.x - armLength - 1.5f; } }
        public float ToX { get { return transform.position.x + armLength + 1.5f; } }
        public float FloorY { get { return floorY; } }
    }

    /// <summary>
    /// A stone that drops from a crack in the ceiling, again and again, and then lies on the floor for a moment as a
    /// block to jump. Tell: its shadow on the floor grows (and dust trickles) for 0.8 s before it falls. Whoever is
    /// already right under it when it starts to fall couldn't do anything about it: it spares them.
    /// </summary>
    public class FallingStone : MonoBehaviour, ITimedHazard
    {
        public float floorY, dropFrom = 6f, period = 3f, phase;
        const float Warn = 0.8f, Fall = 0.35f, Lie = 1.2f, LieY = 0.45f;
        Transform stone, shadow;
        Collider2D col;
        ParticleSystem dust;
        int landedCycle = int.MinValue, sparedCycle = int.MinValue;
        readonly HashSet<RunnerController> spared = new HashSet<RunnerController>();

        void Awake()
        {
            stone = transform.Find("Stone");
            shadow = transform.Find("Shadow");
            col = stone != null ? stone.GetComponent<Collider2D>() : null;
            var d = transform.Find("Dust");
            if (d != null) dust = d.GetComponent<ParticleSystem>();
            var hz = stone != null ? stone.GetComponent<Hazard>() : null;
            if (hz != null) hz.armedFor = r => !spared.Contains(r);
            TimedHazards.All.Add(this);
        }
        void OnDestroy() { TimedHazards.All.Remove(this); }

        /// <summary>The stone's height above the floor at this clock time (falling or lying = out and dangerous).</summary>
        float StoneAt(float clock, out bool falling, out bool lying)
        {
            float u = clock / period + phase;
            float t = (u - Mathf.Floor(u)) * period;
            float fallAt = period - Fall - Lie, lieAt = fallAt + Fall;
            falling = t >= fallAt && t < lieAt;
            lying = t >= lieAt;
            if (falling) { float k = (t - fallAt) / Fall; return Mathf.Lerp(dropFrom, LieY, k * k); }
            return lying ? LieY : dropFrom;
        }

        public bool Hits(Rect body, float clock)
        {
            bool falling, lying;
            float y = StoneAt(clock, out falling, out lying);
            return (falling || lying) && TimedHazards.CircleHits(body, new Vector2(transform.position.x, floorY + y), 0.55f);
        }
        public float FromX { get { return transform.position.x - 1f; } }
        public float ToX { get { return transform.position.x + 1f; } }
        public float FloorY { get { return floorY; } }

        void Update()
        {
            float u = RunClock.Now / period + phase;
            int cycle = Mathf.FloorToInt(u);
            float t = (u - cycle) * period;                    // seconds into this cycle
            float warnAt = period - Warn - Fall - Lie;         // idle, then the warning, the fall, the stone lying
            float fallAt = warnAt + Warn;
            bool falling, lying;
            float y = StoneAt(RunClock.Now, out falling, out lying);
            if (falling && sparedCycle != cycle)
            {
                // it starts to fall: who is already under it (or will be before it lands) can't get away
                sparedCycle = cycle;
                spared.Clear();
                foreach (var r in FindObjectsByType<RunnerController>(FindObjectsSortMode.None))
                {
                    if (r == null || r.IsDead) continue;
                    Vector3 p = r.transform.position;
                    float gap = transform.position.x - p.x;
                    if (Mathf.Abs(p.y - 0.92f - floorY) < 3f && gap > -0.9f && gap < Mathf.Max(r.CurrentSpeed, 7f) * Fall + 1.2f) spared.Add(r);
                }
            }
            bool shown = falling || lying;
            if (stone != null)
            {
                stone.localPosition = new Vector3(0f, y, 0f);
                if (stone.gameObject.activeSelf != shown) stone.gameObject.SetActive(shown);
            }
            if (col != null) col.enabled = shown;
            float warn = t >= warnAt && t < fallAt + Fall ? Mathf.Clamp01((t - warnAt) / Warn) : 0f;
            if (shadow != null) shadow.localScale = new Vector3(warn, warn, 1f);
            if (dust != null) { var em = dust.emission; em.enabled = warn > 0f && t < fallAt; }
            if (lying && landedCycle != cycle)
            {
                landedCycle = cycle;   // the thud of it landing
                Particles.Burst(transform.position + new Vector3(0f, LieY, 0f), CastleLook.Stone, 10, 4f, 0.2f, 0.5f, Particles.Tex.Spark, -10f);
            }
        }
    }

    /// <summary>Floor spikes popping up and down in a rhythm: run over while they're down, or jump them.</summary>
    public class PulseSpikes : MonoBehaviour, ITimedHazard
    {
        public float period = 1.6f, phase, upFraction = 0.5f, width = 1.8f;
        Transform spikes;
        float shown = -1f;

        void Awake()
        {
            spikes = transform.Find("Spikes");
            var hz = GetComponent<Hazard>();
            if (hz != null) hz.armedFor = r => Up;
            TimedHazards.All.Add(this);
        }
        void OnDestroy() { TimedHazards.All.Remove(this); }

        /// <summary>Out of the floor right now (only then they hurt).</summary>
        public bool Up { get { return Amount > 0.5f; } }

        float Amount { get { return AmountAt(RunClock.Now); } }

        public bool Hits(Rect body, float clock)
        {
            if (AmountAt(clock) <= 0.3f) return false;
            var strip = new Rect(transform.position.x - 0.2f, transform.position.y, width + 0.4f, 0.55f);
            return strip.Overlaps(body);
        }
        public float FromX { get { return transform.position.x - 1f; } }
        public float ToX { get { return transform.position.x + width + 1f; } }
        public float FloorY { get { return transform.position.y; } }

        float AmountAt(float clock)
        {
            {
                float f = Mathf.Repeat(clock / period + phase, 1f);
                // up for upFraction of the cycle, with a quick rise and fall at both ends
                float up = f < upFraction ? 1f : 0f;
                float edge = 0.06f;
                if (f < edge) up = f / edge;
                else if (f >= upFraction && f < upFraction + edge) up = 1f - (f - upFraction) / edge;
                return up;
            }
        }

        void Update()
        {
            float a = Amount;
            if (spikes != null && !Mathf.Approximately(a, shown)) { shown = a; spikes.localScale = new Vector3(1f, Mathf.Lerp(0.1f, 1f, a), 1f); }
        }
    }

    /// <summary>
    /// A chase (practice on the castle): when your runner passes triggerX on this floor, a giant boulder (escape by
    /// climbing to a higher floor) or a huge Dark Mage spirit (escape by going down) comes from behind, a bit faster
    /// than you. Caught on this floor = a crash (a shield breaks instead). Gives up at endX or after MaxSeconds.
    /// </summary>
    public class CastleChase : MonoBehaviour
    {
        /// <summary>Tests switch the chases off.</summary>
        public static bool Enabled = true;
        public enum Kind { Boulder, Spirit }
        public Kind kind;
        public float triggerX, floorTop, endX;
        public const float StartGap = 20f, Faster = 2f, MaxSeconds = 13f, BoulderR = 1.4f;   // catches you after ~10 s on its floor

        LevelGenerator level;
        RunnerController target;
        float px, startedAt = -1f;
        bool done;
        Transform pursuer;
        StickmanVisual spirit;

        public bool Running { get { return startedAt >= 0f && !done; } }

        bool OnFloor(float y) { return y >= floorTop - 1f && y < floorTop + (kind == Kind.Boulder ? 3.6f : 6f); }

        void Update()
        {
            if (done || !Enabled) return;
            var g = Net.MultiplayerGame.Instance;
            if (g == null || g.runner == null) return;
            var r = g.runner;
            Vector3 p = r.transform.position;
            if (startedAt < 0f)
            {
                if (!r.IsRunning || r.IsDead || p.x < triggerX || p.x > triggerX + 8f || !OnFloor(p.y)) return;
                Begin(r);
                return;
            }
            // over: crashed, sent back (second life), out of time, or the pursuer hit the end wall
            if (r != target || r.IsDead || !r.IsRunning || p.x < px - 6f || Time.time - startedAt > MaxSeconds || px > endX) { End(); return; }
            if (level == null) level = r.level;
            float v = (level != null ? level.SpeedAt(level.DistanceOf(px)) : r.CurrentSpeed) + Faster;
            px += v * Time.deltaTime;
            Place();
            float reach = kind == Kind.Boulder ? BoulderR : 1.2f;
            if (OnFloor(p.y) && px + reach >= p.x - 0.3f)
            {
                r.CaughtBy(kind == Kind.Boulder ? "crushed" : "spirit");
                End();
            }
        }

        void Begin(RunnerController r)
        {
            target = r;
            level = r.level;
            startedAt = Time.time;
            px = r.transform.position.x - StartGap;
            pursuer = new GameObject(kind == Kind.Boulder ? "Boulder" : "Spirit").transform;
            pursuer.SetParent(transform, false);
            if (kind == Kind.Boulder)
            {
                Color edge = NeonDraw.Hdr(CastleLook.Stone, 2f), crack = NeonDraw.Hdr(CastleLook.Edge, 1.4f, 0.8f);
                var body = new GameObject("Body").transform;
                body.SetParent(pursuer, false);
                NeonDraw.Fill(body, "Fill", Vector2.zero, new Vector2(BoulderR * 1.4f, BoulderR * 1.4f), CastleLook.Fill, 22);
                NeonDraw.Line(body, "Rim", edge, 0.1f, true, NeonDraw.CirclePoints(Vector2.zero, BoulderR, 22), 23);
                NeonDraw.Line(body, "Crack", crack, 0.06f, false, new[] { new Vector3(-0.9f, 0.6f), new Vector3(-0.2f, 0.1f), new Vector3(0.3f, 0.5f), new Vector3(0.9f, -0.2f) }, 23);
                NeonDraw.Line(body, "Crack", crack, 0.06f, false, new[] { new Vector3(-0.6f, -0.8f), new Vector3(0f, -0.3f), new Vector3(0.4f, -0.9f) }, 23);
                Particles.DarkFlames(pursuer, new Vector3(-0.6f, -BoulderR + 0.2f, 0f), 18f, new Vector3(1.2f, 0.2f, 0.01f), 0.6f, 0.35f, 21);
                AudioManager.Play(Sfx.Explosion, 0.7f, 0.45f);   // a deep rumble
                CameraFollow.Shake(0.18f, 1.2f);
            }
            else
            {
                // the Dark Mage himself, three times as big, see-through, floating on dark flames
                var vis = new GameObject("Mage");
                vis.transform.SetParent(pursuer, false);
                vis.transform.localScale = new Vector3(3f, 3f, 1f);
                spirit = vis.AddComponent<StickmanVisual>();
                spirit.SetColor(Cosmetics.DarkLight, 2.4f, 0.75f);
                var outfit = vis.AddComponent<StickmanOutfit>();
                var look = new Look(0, 0);
                for (int i = 0; i < Cosmetics.Slots; i++) { var s = (CosmeticSlot)i; look[s] = Cosmetics.DarkMage(s); }
                outfit.look = look;
                Particles.DarkFlames(pursuer, new Vector3(0f, -2.2f, 0f), 30f, new Vector3(1.6f, 0.4f, 0.01f), 1.2f, 0.6f, 18);
                AudioManager.Play(Sfx.DmGoFlames, 0.9f, 0.75f);   // its flames roar up behind you
            }
            Place();
        }

        void Place()
        {
            if (pursuer == null) return;
            if (kind == Kind.Boulder)
            {
                pursuer.position = new Vector3(px, floorTop + BoulderR, 0f);
                var body = pursuer.Find("Body");
                if (body != null) body.localRotation = Quaternion.Euler(0f, 0f, -px / BoulderR * Mathf.Rad2Deg);
            }
            else
            {
                pursuer.position = new Vector3(px, floorTop + 2.9f + Mathf.Sin(Time.time * 2f) * 0.25f, 0f);
                if (spirit != null) spirit.SetState(false, 12f, true);
            }
        }

        void End()
        {
            done = true;
            if (pursuer == null) return;
            Particles.Burst(pursuer.position, kind == Kind.Boulder ? CastleLook.Stone : Cosmetics.DarkLight, 30, 6f, 0.35f, 0.7f, Particles.Tex.Spark);
            Destroy(pursuer.gameObject);
        }
    }
}
