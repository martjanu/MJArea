using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    // =====================================================================
    // DARK MAGE CASTLE 2.5 km gadgets (docs/design/CASTLE_2500_PLAN.md). Only that map builds them (LevelGenerator.Castle.cs).
    // Every one works per runner (bots too) and is used once per runner; second life gives it back.
    // =====================================================================

    /// <summary>Marks a castle floor slab (an upper path, a bookshelf). Bumping into its side is not a crash:
    /// a mistimed climb or a short jump over a hole just drops you to the floor below.</summary>
    public class CastleSlab : MonoBehaviour { }

    /// <summary>The castle's colours (shared by the track pieces, the decor and the map icon).</summary>
    public static class CastleLook
    {
        public static readonly Color Stone = new Color(0.25f, 0.3f, 0.7f), Edge = new Color(0.45f, 0.78f, 1f),
            Violet = new Color(0.45f, 0.3f, 0.95f), Wall = new Color(0.035f, 0.04f, 0.1f, 1f),
            Fill = new Color(0.05f, 0.055f, 0.13f, 1f), Gold = new Color(1f, 0.78f, 0.35f), Wood = new Color(0.75f, 0.45f, 0.25f),
            Mirror = new Color(0.3f, 0.6f, 1f), Lucky = new Color(0.3f, 1f, 0.45f), Unlucky = new Color(1f, 0.25f, 0.3f),
            Mystery = new Color(0.85f, 0.35f, 1f);

        /// <summary>Dark-blue torch flames (or warm ones for the door torch).</summary>
        public static ParticleSystem Flames(Transform parent, Vector3 at, float rate, float size, int order, bool warm = false)
        {
            var f = Particles.DarkFlames(parent, at, rate, new Vector3(size, size * 0.7f, 0.01f), 0.9f, 0.32f, order);
            var m = f.main;
            m.startColor = warm ? new ParticleSystem.MinMaxGradient(Gold, new Color(1f, 0.45f, 0.15f))
                                : new ParticleSystem.MinMaxGradient(Edge, new Color(0.35f, 0.4f, 1f));
            return f;
        }
    }

    /// <summary>
    /// A chandelier on a rope. Jump into it to grab it: you swing on it like a pendulum, and a tap lets go with a
    /// big throw - UP chandeliers fling you onto the floor above (through the opening in the ceiling), the others
    /// give a normal jump (over a spike chasm). No tap within HangSeconds: you drop.
    /// </summary>
    public class Chandelier : MonoBehaviour
    {
        public static readonly List<Chandelier> All = new List<Chandelier>();
        public const float Rope = 3f, Body = 1f, Radius = Rope + Body, HangSeconds = 1.5f, UpKick = 20f;
        /// <summary>"More action" chandeliers (`pump`): up to MaxSwings back-and-forths; the first time you come forward
        /// again after swinging back you swing up to PumpAngle and from then on a throw goes PumpKick times higher.</summary>
        public const int MaxSwings = 3;
        public const float PumpKick = 1.25f;
        static readonly float PumpAngle = 65f * Mathf.Deg2Rad;
        /// <summary>Grabbing: the runner's centre this close sideways, and this far below the ring.</summary>
        public const float GrabDx = 1.2f, GrabBelowMin = 0.3f, GrabBelowMax = 2.0f;

        /// <summary>A wall after it (WallSwing): bots also check a throw clears it.</summary>
        public float wallFrom = float.NaN, wallTo, wallTop;
        public bool up;
        /// <summary>Swing back and forth to throw further (the "more action" castle); else a 1.5 s hang.</summary>
        public bool pump;
        public Vector2 pivot;
        public float floorTop;
        /// <summary>Where a throw should land (bots aim for it): UP = the slab [from, to] with its top at targetTop;
        /// across = the ground from `from` on (the chasm's far edge).</summary>
        public float targetFrom, targetTo, targetTop;
        public Vector2 Ring { get { return pivot - new Vector2(0f, Rope); } }
        /// <summary>A chandelier chain: the next ring to fly into (null = throw onto the target).</summary>
        public Chandelier next;

        readonly HashSet<RunnerController> used = new HashSet<RunnerController>();
        readonly List<RunnerController> hangers = new List<RunnerController>();
        Transform swing;
        float shownAngle, idleT;

        void Awake() { All.Add(this); swing = transform.Find("Swing"); }
        void OnDestroy() { All.Remove(this); }

        /// <summary>How far from the ring it still catches you (a chain's next ring reaches out further).</summary>
        public float grabDx = GrabDx, grabBelowMax = GrabBelowMax;

        // ---- one chandelier for everyone (developer, 2026-11-04): whoever swings it leaves it swinging; the next runner
        // catches the ring where it is now and swings on from that angle. Two can hang on it at once (they swing
        // together). Let go, it calms down to hanging straight in ~2 s. Online every machine gets the grabs / swings /
        // releases of the others (NetPlayer.RPC_Chandelier) and keeps its own copy of the swing.

        /// <summary>The network's name for it (the same on every machine: the track is built in the same order).</summary>
        public int Id;
        /// <summary>The shared swing right now: the angle (0 = straight down, + = forward) and how fast it turns.</summary>
        public float theta, omega;
        /// <summary>Raised when a runner here grabs, swings (now and then) or lets go: the network passes it on.</summary>
        public static System.Action<RunnerController, Chandelier, bool> Moved;
        /// <summary>Calming down after a release: a damped swing, back to straight down in ~2 s.</summary>
        const float Damping = 3f, G = 34.3f;   // (the runner's gravity: 9.81 x 3.5)
        float remoteUntil = -1f;

        /// <summary>Where the ring is at the shared angle now.</summary>
        public Vector2 RingNow { get { return pivot + new Vector2(Mathf.Sin(theta), -Mathf.Cos(theta)) * Rope; } }
        /// <summary>The runner who swings it now (the first one on it).</summary>
        public RunnerController Driver { get { return hangers.Count > 0 ? hangers[0] : null; } }
        public bool HasHangers { get { return hangers.Count > 0; } }

        /// <summary>The swinging runner moves it.</summary>
        public void Drive(float th, float om) { theta = th; omega = om; }

        /// <summary>Left swinging, it swings no wider than this: a ring thrown far up (a pumped throw goes to ~65 deg)
        /// would hang so high and far out that the next runner couldn't reach it at all - over spikes, a death nobody
        /// could avoid. Within 30 deg it's still catchable, just harder to time.</summary>
        public static readonly float LeftSwingMax = 30f * Mathf.Deg2Rad;

        /// <summary>Let go of: the swing it keeps is cut down to LeftSwingMax (the same on every machine).</summary>
        public void Released()
        {
            theta = Mathf.Clamp(theta, -LeftSwingMax, LeftSwingMax);
            // no more speed than would carry it past LeftSwingMax
            float room = Mathf.Max(0f, Mathf.Cos(theta) - Mathf.Cos(LeftSwingMax));
            float maxOmega = Mathf.Sqrt(2f * G / Radius * room);
            omega = Mathf.Clamp(omega, -maxOmega, maxOmega);
        }

        /// <summary>Another player (online) grabbed / swings it (`hanging`) or let it go: take over their swing. While
        /// they hang on it the rope is drawn to their ghost (so they never hang in the air next to it).</summary>
        public void Remote(float th, float om, bool hanging, Transform ghost)
        {
            if (HasHangers) return;   // someone here is on it: ours drives it
            theta = th; omega = om;
            remoteUntil = hanging ? Time.time + 0.35f : -1f;   // their reports stop coming: it swings free
            if (!hanging) Released();
            remoteGhost = hanging ? ghost : null;
        }
        Transform remoteGhost;

        void FixedUpdate()
        {
            if (HasHangers) return;
            float dt0 = Time.fixedDeltaTime;
            if (Time.time < remoteUntil)
            {
                // someone online swings on it: keep it swinging smoothly between their reports (10 a second)
                omega += -(G / Radius) * Mathf.Sin(theta) * dt0;
                theta += omega * dt0;
                return;
            }
            // free (nobody on it, here or online): a damped swing back to hanging straight down
            if (Mathf.Abs(theta) < 0.0005f && Mathf.Abs(omega) < 0.0005f) { theta = omega = 0f; return; }
            float dt = Time.fixedDeltaTime;
            omega += (-(G / Radius) * Mathf.Sin(theta) - Damping * omega) * dt;
            theta += omega * dt;
        }

        /// <summary>Swinging (someone just left it, or is on it): not hanging still.</summary>
        public bool Disturbed { get { return HasHangers || Mathf.Abs(theta) > 0.03f || Mathf.Abs(omega) > 0.08f; } }

        /// <summary>Bots: where the ring will be `t` seconds from now if nobody touches it (the damped swing).</summary>
        public Vector2 RingAfter(float t)
        {
            float th = theta, om = omega;
            const float dt = 0.02f;
            for (float k = 0f; k < t; k += dt)
            {
                om += (-(G / Radius) * Mathf.Sin(th) - Damping * om) * dt;
                th += om * dt;
            }
            return pivot + new Vector2(Mathf.Sin(th), -Mathf.Cos(th)) * Rope;
        }

        /// <summary>Would a runner centred here catch a ring at `ring` (the same test as CanGrab)?</summary>
        public bool Catches(Vector2 center, Vector2 ring)
        {
            float below = ring.y - center.y;
            return Mathf.Abs(center.x - ring.x) < grabDx && below > GrabBelowMin && below < grabBelowMax;
        }

        public bool CanGrab(RunnerController r, Vector2 center)
        {
            if (used.Contains(r)) return false;
            var ring = RingNow;
            float below = ring.y - center.y;
            return Mathf.Abs(center.x - ring.x) < grabDx && below > GrabBelowMin && below < grabBelowMax;
        }

        /// <summary>Practice castle (`tilt`): a tap throws the way the chandelier leans - forward (right) or back (left) -
        /// once it leans TiltMin or more; nearer straight down you just drop.</summary>
        public bool tilt;
        /// <summary>The library tower: a throw has only the swing's own speed (no running speed), the same both ways.</summary>
        public bool swingOnly;
        public static readonly float TiltMin = 25f * Mathf.Deg2Rad;
        /// <summary>A throw's slowest sideways speed (a tilted chandelier always sends you that way a little).</summary>
        public const float SwingBase = 2f;

        /// <summary>"More action" chandeliers (`pump`) only let go while tilted forward: a tap while you swing back does
        /// nothing. With `tilt` a tap always counts (a throw either way, or a drop).</summary>
        public bool CanLetGo(HangState s) { return tilt || !pump || s.theta >= 0f; }

        /// <summary>Which way a tap now throws you: +1 forward, -1 back (`tilt` only), 0 = you just drop.</summary>
        public int ThrowDir(HangState s) { return DirFor(tilt, s.theta); }
        public static int DirFor(bool tilt, float theta)
        {
            if (!tilt) return 1;
            return theta >= TiltMin ? 1 : theta <= -TiltMin ? -1 : 0;
        }

        /// <summary>The sideways speed of a throw: your running speed, plus (with `pump`) the swing's own forward speed;
        /// with `tilt` back throws (and the tower's throws both ways) only carry the swing's speed.</summary>
        public float ThrowVx(HangState s, float runSpeed) { return VxFor(pump, tilt, swingOnly, s.theta, s.omega, runSpeed); }
        public static float VxFor(bool pump, bool tilt, bool swingOnly, float theta, float omega, float runSpeed)
        {
            float swingV = Mathf.Abs(omega) * Radius * Mathf.Cos(theta);
            if (tilt)
            {
                int dir = DirFor(true, theta);
                if (dir == 0) return 0f;
                if (swingOnly || dir < 0) return dir * (SwingBase + swingV);
            }
            return runSpeed + (pump ? Mathf.Max(0f, omega * Radius * Mathf.Cos(theta)) : 0f);
        }

        public bool UsedBy(RunnerController r) { return used.Contains(r); }
        public void Grab(RunnerController r) { used.Add(r); if (!hangers.Contains(r)) hangers.Add(r); }
        public void LetGo(RunnerController r) { hangers.Remove(r); remoteUntil = -1f; }
        public void ResetFor(RunnerController r) { used.Remove(r); hangers.Remove(r); }

        /// <summary>The runner's centre on the rope at angle theta (0 = straight down, + = forward).</summary>
        public Vector2 CenterAt(float theta) { return pivot + new Vector2(Mathf.Sin(theta), -Mathf.Cos(theta)) * Radius; }

        /// <summary>A runner's swing on a chandelier.</summary>
        public struct HangState
        {
            public float theta, omega, time;
            public int backTurns;
            public bool pumped, done;
        }

        /// <summary>One step of the swing (the same maths for the runner, the bots and the track builder). `done`: time to
        /// drop (after 1.5 s, or with `pump` at the end of the last forward swing).</summary>
        public static void Step(ref HangState s, bool pump, float g, float dt)
        {
            float pt = s.theta, po = s.omega;
            s.omega += -(g / Radius) * Mathf.Sin(s.theta) * dt;
            s.theta += s.omega * dt;
            s.time += dt;
            if (!pump) { if (s.time >= HangSeconds) s.done = true; return; }
            if (po < 0f && s.omega >= 0f) s.backTurns++;   // the back swing is over
            // coming forward again past the bottom: the push carries you up to PumpAngle (more swings add nothing)
            if (!s.pumped && s.backTurns >= 1 && pt < 0f && s.theta >= 0f && s.omega > 0f)
            {
                s.pumped = true;
                s.omega = Mathf.Max(s.omega, Mathf.Sqrt(2f * g / Radius * (1f - Mathf.Cos(PumpAngle))));
            }
            if ((s.backTurns >= MaxSwings && po > 0f && s.omega <= 0f) || s.time > 15f) s.done = true;
        }

        /// <summary>How hard a throw from here goes up (UP chandeliers always the big throw).</summary>
        public float Kick(bool pumped, float jumpVelocity) { return up ? UpKick : jumpVelocity * (pumped && pump ? PumpKick : 1f); }

        /// <summary>
        /// Would letting go here (centre `c`, running at `v` afterwards, thrown up at `kick`) land on the target?
        /// Simulates the runner's own jump physics (gUp rising, gDown falling) and its body (0.6 x 1.8).
        /// </summary>
        public static bool ThrowLands(bool upThrow, Vector2 c, float v, float kick, float gUp, float gDown, float tFrom, float tTo, float tTop)
        {
            const float dt = 0.01f, hw = 0.3f, hh = 0.9f;
            float x = c.x, y = c.y, vy = kick, prevFeet = c.y - hh;
            for (int i = 0; i < 300; i++)
            {
                vy -= (vy < 0f ? gDown : gUp) * dt;
                y += vy * dt;
                x += v * dt;
                float feet = y - hh;
                bool down = vy < 0f && feet <= tTop && prevFeet > tTop - 0.01f;   // coming down through the target's top
                prevFeet = feet;
                if (upThrow)
                {
                    bool over = x + hw >= tFrom && x - hw <= tTo;
                    if (down && over) return x >= tFrom + 0.15f && x <= tTo - 0.5f;
                    if (over && feet < tTop - 0.03f && y + hh > tTop - 0.8f) return false;   // into the slab's side or underside
                    if (vy < 0f && feet < tTop - 1.5f) return false;
                }
                else
                {
                    if (down && x >= tFrom + 0.1f) return true;
                    if (x + hw >= tFrom && feet < tTop - 0.03f) return false;   // the far edge's face, or down in the chasm
                    if (feet < tTop - 3f) return false;
                }
            }
            return false;
        }

        public bool ThrowLands(Vector2 c, float v, float kick, float gUp, float gDown)
        {
            Vector2 at;
            if (next != null) return ThrowGrabs(c, v, kick, gUp, gDown, next.Ring, floorTop, next.grabDx, next.grabBelowMax, out at);
            return ThrowLands(up, c, v, kick, gUp, gDown, targetFrom, targetTo, targetTop);
        }

        /// <summary>
        /// Does a throw from c (running at v afterwards, up at kick) fly into the grab zone of a ring at `ring`
        /// (the same test as CanGrab, with a little margin)? `at` = where the runner's centre is when it does.
        /// </summary>
        public static bool ThrowGrabs(Vector2 c, float v, float kick, float gUp, float gDown, Vector2 ring, float floor, float dxMax, float belowMax, out Vector2 at)
        {
            float x = c.x, y = c.y, vy = kick;
            at = Vector2.zero;
            for (int i = 0; i < 300; i++)
            {
                vy -= (vy < 0f ? gDown : gUp) * 0.01f;
                y += vy * 0.01f;
                x += v * 0.01f;
                float below = ring.y - y;
                if (Mathf.Abs(x - ring.x) < dxMax - 0.1f && below > GrabBelowMin + 0.1f && below < belowMax - 0.1f) { at = new Vector2(x, y); return true; }
                if ((v >= 0f ? x > ring.x + dxMax : x < ring.x - dxMax) || y - 0.9f < floor) return false;
            }
            return false;
        }

        void Update()
        {
            // the rope shows the shared swing (and a little sway of its own while it hangs still)
            for (int i = hangers.Count - 1; i >= 0; i--) if (hangers[i] == null || hangers[i].Hanging != this) hangers.RemoveAt(i);
            float calm = Mathf.Clamp01(1f - (Mathf.Abs(theta) + Mathf.Abs(omega) * 0.3f) * 10f);
            shownAngle = theta * Mathf.Rad2Deg + (HasHangers ? 0f : Mathf.Sin(Time.time * 1.3f + pivot.x) * 4f * calm);
            // a player online hangs on it: the rope goes to their ghost, wherever the network shows it
            if (!HasHangers && Time.time < remoteUntil && remoteGhost != null && remoteGhost.gameObject.activeInHierarchy)
            {
                Vector2 d = (Vector2)remoteGhost.position - pivot;
                if (d.sqrMagnitude < (Radius + 2f) * (Radius + 2f)) shownAngle = Mathf.Atan2(d.x, -d.y) * Mathf.Rad2Deg;
            }
            if (swing != null) swing.localRotation = Quaternion.Euler(0f, 0f, shownAngle);
        }
    }

    /// <summary>A magic book lying on the floor: step on it and you are a frog for a moment. Jump over it.</summary>
    public class MagicBook : MonoBehaviour
    {
        public static readonly List<MagicBook> All = new List<MagicBook>();
        public const float FrogSeconds = 1.5f;
        readonly HashSet<RunnerController> used = new HashSet<RunnerController>();
        Transform pages;
        void Awake() { All.Add(this); pages = transform.Find("Pages"); }
        void OnDestroy() { All.Remove(this); }
        public bool TryUse(RunnerController r) { return used.Add(r); }
        public void ResetFor(RunnerController r) { used.Remove(r); }
        void Update()
        {
            if (pages != null) pages.localScale = new Vector3(1f, 0.85f + Mathf.Sin(Time.time * 4f + transform.position.x) * 0.15f, 1f);
        }
    }

    /// <summary>
    /// A magic mirror. Running into it moves you: a BLUE mirror to the other path (up or down), the lottery mirror
    /// 20 m forward (glows GREEN) or 10 m back (glows RED). Low enough to jump over. Once per runner.
    /// </summary>
    public class CastleMirror : MonoBehaviour
    {
        public static readonly List<CastleMirror> All = new List<CastleMirror>();
        public enum Kind { Lane, Forward, Back, Mystery }
        public Kind kind;
        /// <summary>Where it sends you (the runner's centre).</summary>
        public Vector3 destination;
        /// <summary>MYSTERY mirror: the places it may send you (another floor, back, forward) - one at random each time.</summary>
        public Vector3[] destinations;
        /// <summary>Where this runner goes this time (a mystery mirror rolls once per use).</summary>
        public Vector3 DestinationFor()
        {
            if (kind != Kind.Mystery || destinations == null || destinations.Length == 0) return destination;
            return destinations[Random.Range(0, destinations.Length)];
        }
        /// <summary>Going through it also gives you a mystery box's effect (the "more action" castle).</summary>
        public bool givesEffect;
        readonly HashSet<RunnerController> used = new HashSet<RunnerController>();
        LineRenderer glass;
        void Awake() { All.Add(this); var g = transform.Find("Glass"); if (g != null) glass = g.GetComponent<LineRenderer>(); }
        void OnDestroy() { All.Remove(this); }
        public bool TryUse(RunnerController r) { return used.Add(r); }
        public void ResetFor(RunnerController r) { used.Remove(r); }
        public bool UsedBy(RunnerController r) { return used.Contains(r); }
        void Update()
        {
            if (glass == null) return;
            var mine = Net.MultiplayerGame.Instance != null ? Net.MultiplayerGame.Instance.runner : null;
            float a = mine != null && used.Contains(mine) ? 0.25f : 0.6f + Mathf.Sin(Time.time * 5f + transform.position.x) * 0.3f;
            var c = glass.startColor; c.a = a; glass.startColor = glass.endColor = c;
        }
    }

    /// <summary>One of the two doors at a fork. A door with a destination is a portal (the torch door skips the
    /// stretch behind it); the other leads into it. Once per runner.</summary>
    public class CastleDoor : MonoBehaviour
    {
        public static readonly List<CastleDoor> All = new List<CastleDoor>();
        public Vector3 destination;
        public bool shortcut;
        readonly HashSet<RunnerController> used = new HashSet<RunnerController>();
        void Awake() { All.Add(this); }
        void OnDestroy() { All.Remove(this); }
        public bool TryUse(RunnerController r) { return used.Add(r); }
        public void ResetFor(RunnerController r) { used.Remove(r); }
    }

    /// <summary>The torch lever on the wall: hit it (jump into it) and the bookshelf ahead swings open for you.
    /// Miss it and the shelf is a block to jump onto.</summary>
    public class CastleLever : TrackSwitch
    {
        [System.NonSerialized] public Collider2D shelf;
        [System.NonSerialized] public Transform shelfDoor, handle;
        float open, want;

        protected override void OnRunnerTriggered(RunnerController r)
        {
            if (r.Collider != null && shelf != null) Physics2D.IgnoreCollision(r.Collider, shelf, true);
        }

        protected override void OnRunnerReset(RunnerController r)
        {
            if (r.Collider != null && shelf != null) Physics2D.IgnoreCollision(r.Collider, shelf, false);
        }

        protected override void Apply(bool on)
        {
            want = on ? 1f : 0f;
            if (handle != null) handle.localRotation = Quaternion.Euler(0f, 0f, on ? -50f : 30f);
            if (on) AudioManager.Play(Sfx.Tick, 0.7f, 0.9f);
        }

        protected override void Tick()
        {
            if (Mathf.Approximately(open, want)) return;
            open = Mathf.MoveTowards(open, want, Time.deltaTime * 4f);
            // the shelf swings round on its hinge (drawn as it turning edge-on)
            if (shelfDoor != null) shelfDoor.localScale = new Vector3(Mathf.Lerp(1f, 0.08f, open), 1f, 1f);
        }
    }

    /// <summary>A barrel or cannonball rolling towards you along the floor, again and again: each one appears out
    /// of a puff of magic at the far end (harmless for a moment), rolls to the near end and is gone. The timing
    /// follows RunClock, so every player meets the same balls. A ball that appears right in front of a runner
    /// (too close to jump it) passes through that runner.</summary>
    public class CastleBarrel : MonoBehaviour, ITimedHazard
    {
        public static readonly List<CastleBarrel> All = new List<CastleBarrel>();
        public float x0, x1, floorY, radius = 0.4f, speed = 5f, phase;
        public bool cannonball;
        /// <summary>Practice: a ball that would come out right in front of a runner doesn't come at all this time
        /// (instead of passing through them - no fake hazards).</summary>
        public bool skipNotSpare;
        int skipCycle = int.MinValue;
        /// <summary>A gargoyle's fireball: flies at this height (its centre above the floor) instead of rolling.</summary>
        public float lift;
        /// <summary>A spiked ball that bounces along (how high), instead of rolling flat.</summary>
        public float bounce, bounceRate = 4f;
        /// <summary>A gargoyle's eyes and mouth: they glow up just before it spits the next ball (the tell).</summary>
        public LineRenderer[] tell;
        Color[] tellBase;
        const float Grace = 0.35f;
        Collider2D col;
        Transform body;
        int cycle, sparedCycle = int.MinValue;
        readonly HashSet<RunnerController> spared = new HashSet<RunnerController>();

        public float X { get; private set; }
        public float Y { get { return floorY + (lift > 0f ? lift : radius); } }
        /// <summary>A new number for every ball that rolls by (bots hop each one once).</summary>
        public int BallId { get { return GetInstanceID() * 64 + (cycle & 63); } }
        public bool Active { get; private set; }
        float Period { get { return (x1 - x0) / Mathf.Max(0.5f, speed); } }

        void Awake()
        {
            All.Add(this);
            col = GetComponent<Collider2D>();
            body = transform.Find("Body");
            var hz = GetComponent<Hazard>();
            if (hz != null) hz.armedFor = ArmedFor;
        }
        void Start() { if (bounce > 0f) TimedHazards.All.Add(this); }   // bouncing balls: bots look ahead (rolling ones they just hop)
        void OnDestroy() { All.Remove(this); TimedHazards.All.Remove(this); }

        /// <summary>Where the ball is at this clock time (and whether it is out of its puff).</summary>
        Vector2 PosAt(float clock, out bool active)
        {
            float u = clock / Period + phase, f = u - Mathf.Floor(u);
            active = f * Period > Grace;
            float y = floorY + (lift > 0f ? lift : radius) + (bounce > 0f ? bounce * Mathf.Abs(Mathf.Sin(clock * bounceRate)) : 0f);
            return new Vector2(x1 - f * (x1 - x0), y);
        }

        public bool Hits(Rect r, float clock)
        {
            bool active;
            var p = PosAt(clock, out active);
            return active && TimedHazards.CircleHits(r, p, radius * 0.85f);
        }
        public float FromX { get { return x0 - 1f; } }
        public float ToX { get { return x1 + 1f; } }
        float ITimedHazard.FloorY { get { return floorY; } }

        static RunnerController[] landers = new RunnerController[0];
        static int landersFrame = -100;

        /// <summary>
        /// Someone coming down onto this floor (thrown off a chandelier, dropping from the floor above) right in front of
        /// this ball: in the air they couldn't see it coming, so they would land with no time to jump it. This ball isn't
        /// for them (practice / the "no fake hazards" castle: it puffs out instead of passing through).
        /// </summary>
        void SpareLanders(float f)
        {
            if (Time.frameCount - landersFrame > 10) { landers = FindObjectsByType<RunnerController>(FindObjectsSortMode.None); landersFrame = Time.frameCount; }
            foreach (var r in landers)
            {
                if (r == null || r.IsDead || !r.IsRunning || r.IsGrounded || spared.Contains(r)) continue;
                var rb = r.GetComponent<Rigidbody2D>();
                if (rb == null) continue;
                Vector3 p = r.transform.position;
                float dy = p.y - 0.92f - floorY;
                if (dy < 0.3f || dy > 9f) continue;
                float vy = rb.linearVelocity.y, vx = Mathf.Max(rb.linearVelocity.x, 1f), g = vy > 0f ? r.GravityUp : r.GravityDown;
                float land = (vy + Mathf.Sqrt(vy * vy + 2f * g * dy)) / g;   // when the feet reach this floor
                if (land > 1.4f) continue;
                float lx = p.x + vx * land;
                if (lx < x0 - 1f || lx > x1 + 1f) continue;
                if (f + land / Period >= 1f) continue;   // this ball is gone by then
                float bx = x1 - (f + land / Period) * (x1 - x0);
                float gap = bx - lx;
                // meets them within half a second of touching down (or lands on it): no time to see it and jump
                if (gap > -1.2f && gap / (vx + speed) < 0.5f)
                {
                    if (skipNotSpare) skipCycle = cycle; else spared.Add(r);
                    return;
                }
            }
        }

        /// <summary>Can this ball hit this runner (out of its puff, and the runner wasn't at the portal when it came)?</summary>
        public bool ArmedFor(RunnerController r) { return Active && !spared.Contains(r); }

        // the hit box moves with the physics steps too, not only per drawn frame (slow phones, fast-forward)
        void FixedUpdate() { Update(); }
        void Update()
        {
            float u = RunClock.Now / Period + phase;
            cycle = Mathf.FloorToInt(u);
            if (cycle != sparedCycle)
            {
                // a new ball: whoever is just before the portal now couldn't jump it in time - it passes through them
                sparedCycle = cycle;
                spared.Clear();
                foreach (var r in FindObjectsByType<RunnerController>(FindObjectsSortMode.None))
                {
                    if (r == null || r.IsDead) continue;
                    Vector3 p = r.transform.position;
                    float gap = x1 - p.x;
                    if (Mathf.Abs(p.y - 0.92f - floorY) < 3f && gap > -1f && gap < (Mathf.Max(r.CurrentSpeed, 7f) + speed) * 0.6f + 2f)
                    {
                        if (skipNotSpare) skipCycle = cycle; else spared.Add(r);
                    }
                }
            }
            float f = u - cycle;
            X = x1 - f * (x1 - x0);
            if (cycle != skipCycle) SpareLanders(f);
            bool act;
            transform.position = PosAt(RunClock.Now, out act);
            float age = f * Period, left = (1f - f) * Period;
            Active = age > Grace && cycle != skipCycle;
            if (col != null && col.enabled != Active) col.enabled = Active;
            if (body != null)
            {
                float s = cycle == skipCycle ? 0f : Mathf.Clamp01(Mathf.Min(age / Grace, left / 0.2f));
                body.localScale = new Vector3(s, s, 1f);
                if (lift <= 0f) body.localRotation = Quaternion.Euler(0f, 0f, X / radius * Mathf.Rad2Deg);   // rolling towards you
            }
            if (tell != null)
            {
                // the glow builds up over the last 0.8 s before the next ball (and flashes as it comes out)
                if (tellBase == null) { tellBase = new Color[tell.Length]; for (int i = 0; i < tell.Length; i++) tellBase[i] = tell[i].startColor; }
                float k = left < 0.8f ? 1f - left / 0.8f : (age < 0.15f ? 1f : 0f);
                for (int i = 0; i < tell.Length; i++)
                {
                    if (tell[i] == null) continue;
                    var c = Color.Lerp(tellBase[i], NeonDraw.Hdr(new Color(1f, 0.55f, 0.15f), 4f), k);
                    tell[i].startColor = tell[i].endColor = c;
                }
            }
        }
    }

    /// <summary>A bat flapping in its swarm (looks only: the swarm's hit box stays put).</summary>
    public class BatFlap : MonoBehaviour
    {
        public float phase;
        Vector3 home;
        void Awake() { home = transform.localPosition; }
        void Update()
        {
            float t = Time.time * 9f + phase;
            transform.localScale = new Vector3(1f, 0.55f + Mathf.Abs(Mathf.Sin(t)) * 0.6f, 1f);
            transform.localPosition = home + new Vector3(Mathf.Sin(t * 0.21f) * 0.12f, Mathf.Sin(t * 0.37f) * 0.08f, 0f);
        }
    }

    /// <summary>An illusion wall shimmering (the tell: you can run straight through it).</summary>
    public class Shimmer : MonoBehaviour
    {
        LineRenderer[] lines;
        Color[] baseColors;
        void Awake()
        {
            lines = GetComponentsInChildren<LineRenderer>();
            baseColors = new Color[lines.Length];
            for (int i = 0; i < lines.Length; i++) baseColors[i] = lines[i].startColor;
        }
        void Update()
        {
            for (int i = 0; i < lines.Length; i++)
            {
                float k = 0.55f + 0.45f * Mathf.Sin(Time.time * 7f + i * 1.7f + transform.position.x);
                var c = baseColors[i]; c.a *= k;
                lines[i].startColor = lines[i].endColor = c;
            }
        }
    }
}
