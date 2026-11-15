using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    // =====================================================================
    // DARK MAGE CASTLE "more action" (docs/design/CASTLE_ACTION_PLAN.md) - for now built only in PRACTICE on the castle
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

        /// <summary>
        /// Will a runner on this floor be passing over [x0, x1] at some point between `from` and `to` seconds from now?
        /// (An auto-runner can't wait: a crusher / stone that would come down exactly then skips that time - it never
        /// passes through you, it just doesn't come.)
        /// </summary>
        public static bool RunnerArrives(float x0, float x1, float floorY, float from, float to)
        {
            foreach (var r in Object.FindObjectsByType<RunnerController>(FindObjectsSortMode.None))
            {
                if (r == null || r.IsDead || !r.IsRunning) continue;
                Vector3 p = r.transform.position;
                // on this floor - or above it and coming down onto it (dropping off a floor end / through a hole)
                float dy = p.y - 0.92f - floorY;
                if (dy < -2.5f || dy > (r.IsGrounded ? 2.5f : 9f)) continue;
                float v = Mathf.Max(r.CurrentSpeed, 4f);
                float tin = (x0 - 0.3f - p.x) / v, tout = (x1 + 0.3f - p.x) / v;
                if (tout >= from && tin <= to) return true;
            }
            return false;
        }
    }

    /// <summary>A big axe (or a spiked mace on a chain) swinging from the ceiling, its blade / ball sweeping just over your
    /// head: jump at the wrong moment and it gets you.</summary>
    public class SwingAxe : MonoBehaviour, ITimedHazard
    {
        public float amplitude = 55f, period = 2.2f, phase, armLength = 4.3f, floorY;
        /// <summary>From the pivot to the middle of what hurts, and how big that is (for the bots' look-ahead).</summary>
        public float hitReach = 4.6f, hitRadius = 0.75f;
        /// <summary>An axe's crescent blade (wide and flat: three small circles along it), not a mace's ball.</summary>
        public bool blade;
        Transform arm;
        void Awake() { arm = transform.Find("Arm"); TimedHazards.All.Add(this); }
        void OnDestroy() { TimedHazards.All.Remove(this); }
        float Angle(float clock) { return Mathf.Sin((clock / period + phase) * Mathf.PI * 2f) * amplitude; }
        // the hit box moves with the physics steps too, not only per drawn frame (slow phones, fast-forward)
        void FixedUpdate() { Update(); }
        void Update()
        {
            if (arm == null) return;
            arm.localRotation = Quaternion.Euler(0f, 0f, Angle(RunClock.Now));
        }

        public bool Hits(Rect body, float clock)
        {
            float a = Angle(clock) * Mathf.Deg2Rad;
            Vector2 at = (Vector2)transform.position + new Vector2(Mathf.Sin(a) * hitReach, -Mathf.Cos(a) * hitReach);
            if (!blade) return TimedHazards.CircleHits(body, at, hitRadius);
            // (its hit box is 1.6 x 0.75 across the pole's end: a fat circle would make bots dodge thin air)
            var along = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            return TimedHazards.CircleHits(body, at, 0.45f) || TimedHazards.CircleHits(body, at + along * 0.5f, 0.45f) || TimedHazards.CircleHits(body, at - along * 0.5f, 0.45f);
        }
        public float FromX { get { return transform.position.x - hitReach - 1.5f; } }
        public float ToX { get { return transform.position.x + hitReach + 1.5f; } }
        public float FloorY { get { return floorY; } }
    }

    /// <summary>
    /// A lift over a spiked pit that stands level with the floor and, every `period`, slowly sinks into the spikes and
    /// comes back up: whoever is on it when it goes down has to jump off in time. It never goes down just as someone
    /// arrives (they couldn't land on it): that time it stays up. Follows RunClock like the other hazards.
    /// </summary>
    public class SinkingLift : MonoBehaviour
    {
        public float restY, lowY, x0, x1, floorY, period = 3.8f, phase;
        const float Down = 1.0f, Low = 0.5f, Up = 0.8f;
        int decided = int.MinValue, skipCycle = int.MinValue;
        Rigidbody2D body;

        void Awake() { body = GetComponent<Rigidbody2D>(); }

        float YAt(float clock)
        {
            float u = clock / period + phase, t = (u - Mathf.Floor(u)) * period;
            if (Mathf.FloorToInt(u) == skipCycle) return restY;
            float downAt = period - Down - Low - Up;
            if (t < downAt) return restY;
            if (t < downAt + Down) return Mathf.Lerp(restY, lowY, Mathf.SmoothStep(0f, 1f, (t - downAt) / Down));
            if (t < downAt + Down + Low) return lowY;
            return Mathf.Lerp(lowY, restY, Mathf.SmoothStep(0f, 1f, (t - downAt - Down - Low) / Up));
        }

        void FixedUpdate()
        {
            float u = RunClock.Now / period + phase, t = (u - Mathf.Floor(u)) * period;
            int cy = Mathf.FloorToInt(u);
            float downAt = period - Down - Low - Up;
            if (t >= downAt && decided != cy)
            {
                // about to go down: is someone (not on it yet) about to arrive? then not this time
                decided = cy;
                foreach (var r in FindObjectsByType<RunnerController>(FindObjectsSortMode.None))
                {
                    if (r == null || r.IsDead || !r.IsRunning) continue;
                    Vector3 p = r.transform.position;
                    if (Mathf.Abs(p.y - 0.92f - floorY) > 2.5f || p.x >= x0 - 0.2f) continue;   // another floor, or on it / past it
                    float v = Mathf.Max(r.CurrentSpeed, 4f), tin = (x0 - p.x) / v;
                    if (tin < Down + Low + Up + 0.2f) { skipCycle = cy; break; }
                }
            }
            Vector2 at = new Vector2(transform.position.x, YAt(RunClock.Now));
            if (body != null) body.MovePosition(at); else transform.position = at;
        }
    }

    /// <summary>
    /// A stone block in the ceiling that slams down to just over your head and goes back up, in a rhythm. Tell: it
    /// shakes (and dust falls) before it slams. Jump while it's down and it gets you.
    /// </summary>
    public class Crusher : MonoBehaviour, ITimedHazard
    {
        public float floorY, period = 2.4f, phase, downBottom = 2.0f, upBottom = 5f, width = 1.6f, height = 1.2f;
        /// <summary>How long it lies down after a slam (practice: long enough that you often meet it lying there and
        /// must jump it - the slam itself never lands on you, so this is what makes it dangerous).</summary>
        public float stay = 0.5f;
        /// <summary>Practice: a slam that would come down on (or rise into) a runner who can't avoid it skips that time.</summary>
        public bool fair;
        /// <summary>Tests: slams that came down, and ones skipped because a runner would have been under them.</summary>
        public static int Slams, Skips;
        /// <summary>A slam must be over at least this long before a runner gets there (to see it lying and jump it);
        /// later than that it doesn't come this time.</summary>
        public const float SeeItFirst = 0.6f;
        int decided = int.MinValue, skipCycle = int.MinValue, rechecked = int.MinValue;
        const float Shake = 0.45f, Slam = 0.1f, Rise = 0.45f;
        Transform block;
        ParticleSystem dust;
        int slamCycle = int.MinValue;
        void Awake()
        {
            block = transform.Find("Block");
            var d = transform.Find("Dust");
            if (d != null) dust = d.GetComponent<ParticleSystem>();
            TimedHazards.All.Add(this);
        }
        void OnDestroy() { TimedHazards.All.Remove(this); }

        /// <summary>The block's bottom (above the floor) at this clock time; `shake` = the tell is on.</summary>
        float BottomAt(float clock, out bool shake)
        {
            float u = clock / period + phase, t = (u - Mathf.Floor(u)) * period;
            float slamAt = period - Slam - stay - Rise, shakeAt = slamAt - Shake;
            if (Mathf.FloorToInt(u) == skipCycle) { shake = false; return upBottom; }
            shake = t >= shakeAt && t < slamAt;
            if (t < slamAt) return upBottom;
            if (t < slamAt + Slam) return Mathf.Lerp(upBottom, downBottom, (t - slamAt) / Slam);
            if (t < slamAt + Slam + stay) return downBottom;
            return Mathf.Lerp(downBottom, upBottom, (t - slamAt - Slam - stay) / Rise);
        }

        public bool Hits(Rect body, float clock)
        {
            bool shake;
            float b = BottomAt(clock, out shake);
            return new Rect(transform.position.x - width * 0.5f, floorY + b, width, height).Overlaps(body);
        }
        public float FromX { get { return transform.position.x - width - 1f; } }
        public float ToX { get { return transform.position.x + width + 1f; } }
        public float FloorY { get { return floorY; } }

        // the hit box moves with the physics steps too, not only per drawn frame (slow phones, fast-forward)
        void FixedUpdate() { Update(); }
        void Update()
        {
            if (fair)
            {
                // when the shaking would start: is someone going to be right under it as it slams, or as it rises again?
                float u = RunClock.Now / period + phase, t = (u - Mathf.Floor(u)) * period;
                int cy = Mathf.FloorToInt(u);
                float slamAt = period - Slam - stay - Rise, shakeAt = slamAt - Shake, riseAt = slamAt + Slam + stay;
                float x = transform.position.x, hw = width * 0.5f;
                if (t >= shakeAt && decided != cy)
                {
                    decided = cy;
                    // (margins of a few tenths: a runner's speed changes a little - boosts, jolts - and a jump over the
                    // lying slab must not meet it rising)
                    if (TimedHazards.RunnerArrives(x - hw, x + hw, floorY, slamAt - t - 0.2f, slamAt + Slam - t + SeeItFirst)
                        || TimedHazards.RunnerArrives(x - hw, x + hw, floorY, riseAt - t - 0.25f, riseAt + Rise - t + 0.15f)) { skipCycle = cy; Skips++; }
                }
                // a last look just before it falls: someone who came down from the floor above since it began shaking
                if (t >= slamAt - 0.15f && t < slamAt && rechecked != cy && skipCycle != cy)
                {
                    rechecked = cy;
                    if (TimedHazards.RunnerArrives(x - hw, x + hw, floorY, slamAt - t - 0.1f, slamAt + Slam - t + SeeItFirst)) { skipCycle = cy; Skips++; }
                }
            }
            bool shake;
            float b = BottomAt(RunClock.Now, out shake);
            if (block != null) block.localPosition = new Vector3(shake ? Mathf.Sin(Time.time * 60f) * 0.06f : 0f, b + height * 0.5f, 0f);
            if (dust != null) { var em = dust.emission; em.enabled = shake; }
            int cyc = Mathf.FloorToInt(RunClock.Now / period + phase);
            if (b <= downBottom + 0.01f && slamCycle != cyc)
            {
                slamCycle = cyc;
                Slams++;
                Particles.Burst(transform.position + new Vector3(0f, downBottom + height, 0f), CastleLook.Stone, 8, 3f, 0.2f, 0.4f, Particles.Tex.Spark, -8f);
            }
        }
    }

    /// <summary>
    /// A floor stone over a pit that drops away in a rhythm and comes back: a gap to jump while it's gone. Tell: it
    /// shakes first. Several side by side drop one after another, so the gap moves along.
    /// </summary>
    public class TimedCrumble : MonoBehaviour, ITimedHazard
    {
        public float period = 2.6f, phase, floorY, x0, width = 1.2f;
        const float Shake = 0.45f, Gone = 0.7f;
        Collider2D col;
        readonly List<Transform> visuals = new List<Transform>();
        readonly List<Vector3> home = new List<Vector3>();
        void Awake()
        {
            col = GetComponent<Collider2D>();
            foreach (Transform t in transform) { visuals.Add(t); home.Add(t.localPosition); }
            TimedHazards.All.Add(this);
        }
        void OnDestroy() { TimedHazards.All.Remove(this); }

        float T(float clock) { float u = clock / period + phase; return (u - Mathf.Floor(u)) * period; }
        bool GoneAt(float clock) { return T(clock) >= period - Gone; }

        public bool Hits(Rect body, float clock)
        {
            // standing (or landing) on it while it's gone = falling in
            return GoneAt(clock) && body.yMin <= floorY + 0.15f && body.xMax > x0 + 0.25f && body.xMin < x0 + width - 0.25f;
        }
        public float FromX { get { return x0 - 1f; } }
        public float ToX { get { return x0 + width + 1f; } }
        public float FloorY { get { return floorY; } }

        // the hit box moves with the physics steps too, not only per drawn frame (slow phones, fast-forward)
        void FixedUpdate() { Update(); }
        void Update()
        {
            float t = T(RunClock.Now);
            bool gone = t >= period - Gone, shake = !gone && t >= period - Gone - Shake;
            if (col != null && col.enabled == gone) col.enabled = !gone;
            Vector3 off = gone ? new Vector3(0f, -0.9f, 0f) : (shake ? new Vector3(Mathf.Sin(Time.time * 70f) * 0.05f, Mathf.Sin(Time.time * 53f) * 0.03f, 0f) : Vector3.zero);
            for (int i = 0; i < visuals.Count; i++)
            {
                if (visuals[i] == null) continue;
                visuals[i].localPosition = home[i] + off;
                if (visuals[i].gameObject.activeSelf == gone) visuals[i].gameObject.SetActive(!gone);
            }
        }
    }

    /// <summary>
    /// A stone that drops from a crack in the ceiling, again and again, and then lies on the floor for a moment as a
    /// block to jump. Tell: its shadow on the floor grows (and dust trickles) for 0.8 s before it falls. Whoever is
    /// already right under it when it starts to fall couldn't do anything about it: it spares them.
    /// </summary>
    public class FallingStone : MonoBehaviour, ITimedHazard
    {
        public float floorY, dropFrom = 6f, period = 3f, phase;
        /// <summary>It always hurts (practice): nobody is spared for being under it when it starts to fall.</summary>
        public bool real;
        const float Warn = 0.8f, Fall = 0.35f, Lie = 1.2f, LieY = 0.45f;
        Transform stone, shadow;
        Collider2D col;
        ParticleSystem dust;
        int landedCycle = int.MinValue, sparedCycle = int.MinValue, decided = int.MinValue, skipCycle = int.MinValue;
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
            if (Mathf.FloorToInt(u) == skipCycle) { falling = lying = false; return dropFrom; }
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

        // the hit box moves with the physics steps too, not only per drawn frame (slow phones, fast-forward)
        void FixedUpdate() { Update(); }
        void Update()
        {
            float u = RunClock.Now / period + phase;
            int cycle = Mathf.FloorToInt(u);
            float t = (u - cycle) * period;                    // seconds into this cycle
            float warnAt = period - Warn - Fall - Lie;         // idle, then the warning, the fall, the stone lying
            float fallAt = warnAt + Warn;
            if (real && t >= warnAt && decided != cycle)
            {
                // when its shadow would start to grow: someone will be right under it as it falls - this time it stays up
                decided = cycle;
                float x = transform.position.x;
                if (TimedHazards.RunnerArrives(x - 0.6f, x + 0.6f, floorY, fallAt - t - 0.1f, fallAt + Fall - t + 0.05f)) skipCycle = cycle;
            }
            bool falling, lying;
            float y = StoneAt(RunClock.Now, out falling, out lying);
            if (falling && sparedCycle != cycle && !real)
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
            float warn = t >= warnAt && t < fallAt + Fall && cycle != skipCycle ? Mathf.Clamp01((t - warnAt) / Warn) : 0f;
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
            if (spikes != null && !Mathf.Approximately(a, shown)) { shown = a; spikes.localScale = new Vector3(1f, Mathf.Lerp(0.35f, 1f, a), 1f); }   // (the tips always peek out)
        }
    }

    /// <summary>
    /// A chase: when a runner (you or a bot) passes triggerX on this floor, a giant boulder (escape by climbing to a
    /// higher floor) or a huge Dark Mage spirit (escape by going down) comes from behind it, a bit faster than it runs.
    /// Caught on this floor = a crash (a shield breaks instead). Each runner gets its own pursuer; it gives up at endX
    /// or after MaxSeconds.
    /// </summary>
    public class CastleChase : MonoBehaviour
    {
        /// <summary>Tests switch the chases off.</summary>
        public static bool Enabled = true;
        public enum Kind { Boulder, Spirit }
        public Kind kind;
        public float triggerX, floorTop, endX;
        /// <summary>Practice (FloorChase): leaving the floor ends the chase, and the chase goes away when it's over.</summary>
        public bool endOnLeave, oneShot;
        /// <summary>How much faster than the runner it comes (a floor chase: faster, so doing nothing gets you caught).</summary>
        public float faster = Faster;
        /// <summary>Tests: floor chases that ended because the runner got off the floor (a way out it took / the floor simply
        /// ending) or caught it.</summary>
        public static int Escaped, EndedByFloorEnd, Caught;
        static bool FloorEnded(RunnerController r)
        {
            // dropped off the end of an upper floor (not through a hole / mirror / chandelier): no floor piece right under where it left
            return r.level != null && r.level.CastleEndAhead(r.level.CastleFloorAt(r.transform.position.y) + 1, r.transform.position.x - 12f, 14f);
        }
        /// <summary>It gives up after this long (a floor chase: a little after it would have caught you).</summary>
        public float maxSeconds = MaxSeconds;
        /// <summary>FloorChase: the one runner this chase is after (null = whoever passes triggerX).</summary>
        public RunnerController only;
        // StartGap: it appears right at the left edge of the screen (about 7.5 m behind you) - at 20 m it stayed off screen
        // until the last ~2 s, so a chase you escaped from was never seen at all (developer: "nothing changed")
        public const float StartGap = 8f, Faster = 2f, MaxSeconds = 13f, BoulderR = 1.4f;

        static readonly List<CastleChase> all = new List<CastleChase>();
        public static List<CastleChase> All { get { return all; } }
        static RunnerController[] runners = new RunnerController[0];
        static int runnersFrame = -100;

        class Pursuit { public RunnerController r; public float px, started, lastX, offSince = -1f; public Transform obj; public StickmanVisual spirit; public bool done; }
        readonly List<Pursuit> pursuits = new List<Pursuit>();
        readonly HashSet<RunnerController> begun = new HashSet<RunnerController>();
        LevelGenerator level;

        void Awake() { all.Add(this); }
        void OnDestroy() { all.Remove(this); foreach (var p in pursuits) if (p.obj != null) Destroy(p.obj.gameObject); }

        /// <summary>The chase after this runner right now (null = none) - bots then take the way out.</summary>
        public static CastleChase After(RunnerController r)
        {
            foreach (var c in all)
                foreach (var p in c.pursuits)
                    if (!p.done && p.r == r) return c;
            return null;
        }

        bool OnFloor(float y) { return y >= floorTop - 1f && y < floorTop + (kind == Kind.Boulder ? 3.6f : 6f); }

        void Update()
        {
            if (!Enabled) return;
            if (Time.frameCount - runnersFrame > 15) { runners = FindObjectsByType<RunnerController>(FindObjectsSortMode.None); runnersFrame = Time.frameCount; }
            foreach (var r in runners)
            {
                if (r == null || begun.Contains(r) || !r.IsRunning || r.IsDead || r.IsHidden || (only != null && r != only)) continue;
                Vector3 p = r.transform.position;
                if (p.x < triggerX || p.x > triggerX + 8f || !OnFloor(p.y)) continue;
                begun.Add(r);
                Begin(r);
            }
            foreach (var pu in pursuits) if (!pu.done) Chase(pu);
        }

        void Chase(Pursuit pu)
        {
            var r = pu.r;
            if (r == null) { End(pu); return; }
            Vector3 p = r.transform.position;
            // over: crashed, sent back (second life), out of time, or the pursuer hit the end wall
            if (r.IsDead || !r.IsRunning || p.x < pu.px - 6f || Time.time - pu.started > maxSeconds || pu.px > endX) { End(pu); return; }
            if (level == null) level = r.level;
            if (endOnLeave)
            {
                // got away only once you stand on another floor (developer): a jump, a jump pad or a swing in the air
                // doesn't count - before, 0.4 s higher than 3.6 m (a high jump) already "escaped" it
                bool otherFloor = r.IsGrounded && Mathf.Abs(p.y - (floorTop + 0.92f)) > 2f;
                if (!otherFloor) pu.offSince = -1f;
                else if (pu.offSince < 0f) pu.offSince = Time.time;
                else if (Time.time - pu.offSince > 0.1f) { if (FloorEnded(r)) EndedByFloorEnd++; else Escaped++; End(pu); return; }
            }
            // sent back by a red mirror: the pursuer drops back as far (being thrown into its arms isn't a chase)
            if (p.x < pu.lastX - 2f) pu.px -= pu.lastX - p.x;
            pu.lastX = p.x;
            // always faster than the runner's normal speed where the RUNNER is (developer): only a SPEED / LOSER BOOST
            // outruns it (track speed where the pursuer is - a little behind - was a touch slower)
            // (only as much faster as it needs to reach you ~3 s after the next way out: a fixed +0.6 m/s caught you
            //  before a far way out could be reached)
            float v = (level != null ? level.SpeedAt(level.DistanceOf(p.x)) : r.CurrentSpeed) + Mathf.Max(faster, 0.2f);
            pu.px += v * Time.deltaTime;
            Place(pu);
            float reach = kind == Kind.Boulder ? BoulderR : 1.2f;
            // up on the cubes of a climb (2 m+ over the floor) it can't reach you; back down on its floor it does
            if (OnFloor(p.y) && p.y - floorTop < 2f && pu.px + reach >= p.x - 0.3f)
            {
                if (endOnLeave) Caught++;
                r.CaughtBy(kind == Kind.Boulder ? "crushed" : "spirit");
                End(pu);
            }
        }

        void Begin(RunnerController r)
        {
            var pu = new Pursuit { r = r, started = Time.time, px = r.transform.position.x - StartGap, lastX = r.transform.position.x };
            level = r.level;
            pursuits.Add(pu);
            if (r.isLocalPlayer)
            {
                if (kind == Kind.Boulder) { AudioManager.Play(Sfx.Explosion, 0.7f, 0.45f); CameraFollow.Shake(0.18f, 1.2f); }   // a deep rumble
                else AudioManager.Play(Sfx.DmGoFlames, 0.9f, 0.75f);   // its flames roar up behind you
            }
            Place(pu);
        }

        /// <summary>Is this runner on screen as "the one you play / watch"? Everyone sees only the pursuer after their own
        /// runner - or after the runner they spectate.</summary>
        public static bool Shown(RunnerController r)
        {
            if (r == null) return false;
            if (r.isLocalPlayer) return true;
            if (follow == null && Camera.main != null) follow = Camera.main.GetComponent<CameraFollow>();
            return follow != null && follow.target == r.transform;
        }
        static CameraFollow follow;

        /// <summary>The boulder: a big cracked stone rolling on dark flames (`Body` turns as it rolls).</summary>
        public static Transform MakeBoulder(Transform parent)
        {
            var obj = new GameObject("Boulder").transform;
            obj.SetParent(parent, false);
            Color edge = NeonDraw.Hdr(CastleLook.Stone, 2f), crack = NeonDraw.Hdr(CastleLook.Edge, 1.4f, 0.8f);
            var body = new GameObject("Body").transform;
            body.SetParent(obj, false);
            NeonDraw.Fill(body, "Fill", Vector2.zero, new Vector2(BoulderR * 1.4f, BoulderR * 1.4f), CastleLook.Fill, 22);
            NeonDraw.Line(body, "Rim", edge, 0.1f, true, NeonDraw.CirclePoints(Vector2.zero, BoulderR, 22), 23);
            NeonDraw.Line(body, "Crack", crack, 0.06f, false, new[] { new Vector3(-0.9f, 0.6f), new Vector3(-0.2f, 0.1f), new Vector3(0.3f, 0.5f), new Vector3(0.9f, -0.2f) }, 23);
            NeonDraw.Line(body, "Crack", crack, 0.06f, false, new[] { new Vector3(-0.6f, -0.8f), new Vector3(0f, -0.3f), new Vector3(0.4f, -0.9f) }, 23);
            Particles.DarkFlames(obj, new Vector3(-0.6f, -BoulderR + 0.2f, 0f), 18f, new Vector3(1.2f, 0.2f, 0.01f), 0.6f, 0.35f, 21);
            return obj;
        }

        /// <summary>The Dark Mage himself, three times as big, see-through, floating on dark flames.</summary>
        public static Transform MakeSpirit(Transform parent, out StickmanVisual spirit)
        {
            var obj = new GameObject("Spirit").transform;
            obj.SetParent(parent, false);
            var vis = new GameObject("Mage");
            vis.transform.SetParent(obj, false);
            vis.transform.localScale = new Vector3(3f, 3f, 1f);
            spirit = vis.AddComponent<StickmanVisual>();
            spirit.SetColor(Cosmetics.DarkLight, 2.4f, 0.75f);
            var outfit = vis.AddComponent<StickmanOutfit>();
            var look = new Look(0, 0);
            for (int i = 0; i < Cosmetics.Slots; i++) { var s = (CosmeticSlot)i; look[s] = Cosmetics.DarkMage(s); }
            outfit.look = look;
            Particles.DarkFlames(obj, new Vector3(0f, -2.2f, 0f), 30f, new Vector3(1.6f, 0.4f, 0.01f), 1.2f, 0.6f, 18);
            return obj;
        }

        /// <summary>Draws a pursuer only while its runner is the one you play or watch (others' run unseen).</summary>
        void UpdateVisual(Pursuit pu)
        {
            bool want = Shown(pu.r);
            if (want && pu.obj == null) pu.obj = kind == Kind.Boulder ? MakeBoulder(transform) : MakeSpirit(transform, out pu.spirit);
            else if (!want && pu.obj != null) { Destroy(pu.obj.gameObject); pu.obj = null; pu.spirit = null; }
        }

        void Place(Pursuit pu)
        {
            // for the network (someone spectating this runner online) and for drawing it here
            if (pu.r != null) pu.r.SetPursuer(kind == Kind.Boulder ? 1 : 2, kind == Kind.Boulder ? new Vector3(pu.px, floorTop + BoulderR, 0f) : new Vector3(pu.px, floorTop + 2.9f, 0f));
            UpdateVisual(pu);
            if (pu.obj == null) return;
            if (kind == Kind.Boulder)
            {
                pu.obj.position = new Vector3(pu.px, floorTop + BoulderR, 0f);
                var body = pu.obj.Find("Body");
                if (body != null) body.localRotation = Quaternion.Euler(0f, 0f, -pu.px / BoulderR * Mathf.Rad2Deg);
            }
            else
            {
                pu.obj.position = new Vector3(pu.px, floorTop + 2.9f + Mathf.Sin(Time.time * 2f) * 0.25f, 0f);
                if (pu.spirit != null) pu.spirit.SetState(false, 12f, true);
            }
        }

        void End(Pursuit pu)
        {
            pu.done = true;
            if (pu.r != null) pu.r.SetPursuer(0, Vector3.zero);
            if (oneShot) Destroy(gameObject, 0.05f);
            if (pu.obj == null) return;
            Particles.Burst(pu.obj.position, kind == Kind.Boulder ? CastleLook.Stone : Cosmetics.DarkLight, 30, 6f, 0.35f, 0.7f, Particles.Tex.Spark);
            Destroy(pu.obj.gameObject);
            pu.obj = null;
        }
    }

    /// <summary>A pursuer (boulder / spirit) drawn from network data: another player's, while you spectate them.</summary>
    public class PursuerView
    {
        readonly Transform parent;
        Transform obj;
        StickmanVisual spirit;
        int shownKind;

        public PursuerView(Transform parent) { this.parent = parent; }

        public void Show(int kind, Vector3 pos)
        {
            if (kind != shownKind)
            {
                if (obj != null) Object.Destroy(obj.gameObject);
                obj = null; spirit = null;
                shownKind = kind;
                if (kind == 1) obj = CastleChase.MakeBoulder(parent);
                else if (kind == 2) obj = CastleChase.MakeSpirit(parent, out spirit);
            }
            if (obj == null) return;
            if (kind == 1)
            {
                obj.position = pos;
                var body = obj.Find("Body");
                if (body != null) body.localRotation = Quaternion.Euler(0f, 0f, -pos.x / CastleChase.BoulderR * Mathf.Rad2Deg);
            }
            else
            {
                obj.position = pos + new Vector3(0f, Mathf.Sin(Time.time * 2f) * 0.25f, 0f);
                if (spirit != null) spirit.SetState(false, 12f, true);
            }
        }
    }
}
