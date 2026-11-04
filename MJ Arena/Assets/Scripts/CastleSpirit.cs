using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// The Dark Mage spirit of the finish straight (practice castle for now): it sits on a chair at the straight's start
    /// reading its spell book. When a runner is WakeAfter m past it, it gets up and floats after that runner (every runner
    /// gets their own), Faster than the base speed - and faster still when it has fallen far behind (Rubber), so it stays
    /// close: taking boxes alone doesn't get you away, you need what's in them. LIGHTNING stuns your own pursuer, soap on
    /// the floor makes any pursuer slip, SPEED BOOST runs, a SHIELD breaks and throws it back. Caught = a crash (second
    /// life as usual). Within HearFrom m you hear its flames.
    /// </summary>
    public class FinishSpirit : MonoBehaviour
    {
        // (tuned with Dev/SprintSpiritCheck, 3 bots that take boxes and hit each other: about half get caught)
        public const float WakeAfter = 40f, Faster = 4.5f, Near = 15f, Rubber = 0.12f, ZapStun = 1.3f, SlipStun = 0.9f,
            ShieldPush = 20f, HearFrom = 75f, Reach = 1.2f;

        public float chairX, floorTop, endX;
        /// <summary>(Old test switch: every runner is chased now - you, bot-match bots, the host's room bots.)</summary>
        public static bool ChaseEveryone;
        /// <summary>Tests: the runner it chases (else your own).</summary>
        public static RunnerController TestTarget;

        class Pursuit
        {
            public RunnerController r;
            public float px, lastX, stunUntil, nextRoar, closest = float.MaxValue;
            public Transform mage;
            public StickmanVisual vis;
            public bool done;
        }
        readonly List<Pursuit> pursuits = new List<Pursuit>();
        readonly HashSet<RunnerController> woken = new HashSet<RunnerController>();
        Transform mage, book;
        StickmanVisual vis;
        bool onChair = true;

        /// <summary>Chasing anyone now.</summary>
        public bool Chasing { get { foreach (var p in pursuits) if (!p.done) return true; return false; } }
        /// <summary>How far behind this runner its pursuer is now (NaN = none).</summary>
        public float GapOf(RunnerController r) { var p = Of(r); return p != null && !p.done ? r.transform.position.x - p.px : float.NaN; }
        /// <summary>The closest its pursuer has come to this runner (NaN = never chased).</summary>
        public float ClosestOf(RunnerController r) { var p = Of(r); return p != null && p.closest < float.MaxValue ? p.closest : float.NaN; }
        public float Gap { get { var r = TestTarget; return r != null ? GapOf(r) : float.NaN; } }

        Pursuit Of(RunnerController r) { foreach (var p in pursuits) if (p.r == r) return p; return null; }

        void Awake()
        {
            mage = transform.Find("Mage");
            if (mage != null) vis = mage.GetComponent<StickmanVisual>();
            book = transform.Find("Book");
            RunnerController.LightningCast += OnLightning;
        }
        void OnDestroy() { RunnerController.LightningCast -= OnLightning; }

        void OnLightning(RunnerController caster)
        {
            var p = Of(caster);
            if (p == null || p.done) return;
            p.stunUntil = Time.time + ZapStun;
            if (p.mage == null) return;   // a bot's pursuer: nobody sees it
            LightningFx.Strike(p.mage.position, caster.Outfit != null ? caster.Outfit.look[CosmeticSlot.Lightning] : 0);
            if (p.vis != null) p.vis.Stun = StunKind.Zapped;
        }

        bool Chases(RunnerController r)
        {
            if (TestTarget != null) return r == TestTarget;
            return true;   // every runner run on this machine (others' runners are chased on their own machines)
        }

        void FixedUpdate()
        {
            foreach (var r in FindObjectsByType<RunnerController>(FindObjectsSortMode.None))
                if (r != null && !woken.Contains(r) && Chases(r) && r.IsRunning && !r.IsDead && r.transform.position.x > chairX + WakeAfter) Wake(r);
            float now = Time.time, dt = Time.fixedDeltaTime;
            foreach (var p in pursuits)
            {
                if (p.done) continue;
                var t = p.r;
                if (t == null || t.Finished || !t.IsRunning || t.IsDead || p.px > endX) { End(p); continue; }
                float x = t.transform.position.x;
                // sent back (second life): it drops back as far, and never starts right on top of you
                if (x < p.lastX - 2f) p.px = Mathf.Min(p.px - (p.lastX - x), x - ShieldPush);
                p.lastX = x;
                if (now >= p.stunUntil)
                {
                    if (p.vis != null && p.vis.Stun != StunKind.None) p.vis.Stun = StunKind.None;
                    float prev = p.px, gap = x - p.px;
                    p.px += (t.level.SpeedAt(t.level.DistanceOf(p.px)) + Faster + Mathf.Max(0f, gap - Near) * Rubber) * dt;
                    // soap on the floor: it slips on it (and the soap is gone)
                    foreach (var s in Soap.All)
                        if (s != null && s.Landed && !s.Used && s.X > prev && s.X <= p.px)
                        {
                            Soap.Remove(s.Id);
                            p.stunUntil = now + SlipStun;
                            if (p.vis != null) p.vis.Stun = StunKind.Slipped;
                            break;
                        }
                }
                p.closest = Mathf.Min(p.closest, x - p.px);
                if (p.px + Reach >= x - 0.3f)
                {
                    bool shield = t.HasShield;
                    t.CaughtBy("spirit");
                    if (shield) p.px = x - ShieldPush;   // the shield throws it back
                }
                // its flames when it's close
                if (t.isLocalPlayer && x - p.px < HearFrom && now >= p.nextRoar)
                {
                    float k = 1f - Mathf.Clamp01((x - p.px) / HearFrom);
                    AudioManager.Play(Sfx.DmGoFlames, Mathf.Lerp(0.25f, 0.95f, k), Mathf.Lerp(0.7f, 0.85f, k));
                    p.nextRoar = now + Mathf.Lerp(1.6f, 0.8f, k);
                }
            }
        }

        void Wake(RunnerController r)
        {
            woken.Add(r);
            var p = new Pursuit { r = r, px = chairX, lastX = r.transform.position.x };
            // everyone sees only the spirit after their own runner (or the one they spectate: drawn in Update)
            if (!r.isLocalPlayer) { pursuits.Add(p); return; }
            if (onChair && mage != null)
            {
                // the one on the chair gets up for the first runner; the others get a copy of it
                onChair = false;
                p.mage = mage; p.vis = vis;
                if (book != null) book.gameObject.SetActive(false);
            }
            else if (mage != null)
            {
                var copy = Instantiate(mage.gameObject, transform);
                copy.name = "Mage";
                p.mage = copy.transform; p.vis = copy.GetComponent<StickmanVisual>();
            }
            if (p.vis != null) { p.vis.Frozen = StickmanVisual.FrozenPose.None; p.vis.HoldBook = true; }
            if (p.mage != null) Particles.Burst(p.mage.position, Cosmetics.DarkLight, 30, 6f, 0.35f, 0.7f, Particles.Tex.Spark);
            if (r.isLocalPlayer) AudioManager.Play(Sfx.DmGoFlames, 0.9f, 0.75f);
            pursuits.Add(p);
        }

        void End(Pursuit p)
        {
            p.done = true;
            if (p.r != null) p.r.SetPursuer(0, Vector3.zero);
            if (p.mage == null) return;
            Particles.Burst(p.mage.position, Cosmetics.DarkLight, 30, 6f, 0.35f, 0.7f, Particles.Tex.Spark);
            p.mage.gameObject.SetActive(false);
        }

        void Update()
        {
            if (onChair && mage != null)
            {
                // reading on its chair, turning a page now and then
                mage.position = new Vector3(chairX + 0.1f, floorTop + 1.95f, 0f);   // (on the seat: the sitting pose has its hip 0.75 m below its centre)
                if (vis != null) vis.SetState(true, 0f, false);
                if (book != null) book.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 0.9f) * 4f);
            }
            foreach (var p in pursuits)
            {
                if (p.done) continue;
                if (p.r != null) p.r.SetPursuer(2, new Vector3(p.px, floorTop + 2.9f, 0f));   // for whoever spectates this runner online
                // a bot's pursuer is drawn only while you spectate that bot
                bool want = CastleChase.Shown(p.r);
                if (want && p.mage == null && mage != null && !p.r.isLocalPlayer)
                {
                    var copy = Instantiate(mage.gameObject, transform);
                    copy.name = "Mage";
                    copy.SetActive(true);
                    p.mage = copy.transform; p.vis = copy.GetComponent<StickmanVisual>();
                    if (p.vis != null) { p.vis.Frozen = StickmanVisual.FrozenPose.None; p.vis.HoldBook = true; }
                }
                else if (!want && p.mage != null && !p.r.isLocalPlayer) { Destroy(p.mage.gameObject); p.mage = null; p.vis = null; }
                if (p.mage == null) continue;
                // floating after its runner, three times your size, on its dark flames
                p.mage.localScale = Vector3.Lerp(p.mage.localScale, new Vector3(3f, 3f, 1f), 1f - Mathf.Exp(-Time.deltaTime * 3f));
                p.mage.position = new Vector3(p.px, floorTop + 2.9f + Mathf.Sin(Time.time * 2f + p.r.GetInstanceID()) * 0.25f, 0f);
                if (p.vis != null) p.vis.SetState(false, 12f, true);
            }
        }
    }
}
