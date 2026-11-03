using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// The Dark Mage spirit of the finish straight (practice castle for now): it sits on a chair at the straight's start
    /// reading its spell book. When you are WakeAfter m past it, it gets up and floats after you, Faster than your base
    /// speed - left alone it catches you long before the finish (a crash; second life as usual). The straight's boxes
    /// are the way out: LIGHTNING stuns it, your soap makes it slip when it gets there, SPEED BOOST outruns it, a
    /// SHIELD breaks and throws it back. Within HearFrom m you hear its flames.
    /// </summary>
    public class FinishSpirit : MonoBehaviour
    {
        public const float WakeAfter = 40f, Faster = 4.5f, ZapStun = 1.5f, SlipStun = 1f, ShieldPush = 20f, HearFrom = 75f, Reach = 1.2f;

        public float chairX, floorTop, endX;

        RunnerController target;
        bool chasing, gone;
        float px, lastX, stunUntil, nextRoar;
        Transform mage;
        StickmanVisual vis;
        Transform chair, book;

        void Awake()
        {
            mage = transform.Find("Mage");
            if (mage != null) vis = mage.GetComponent<StickmanVisual>();
            chair = transform.Find("Chair");
            book = transform.Find("Book");
            RunnerController.LightningCast += OnLightning;
        }
        void OnDestroy() { RunnerController.LightningCast -= OnLightning; }

        void OnLightning(RunnerController caster)
        {
            if (!chasing || gone || caster != target) return;
            stunUntil = Time.time + ZapStun;
            LightningFx.Strike(mage.position, caster.Outfit != null ? caster.Outfit.look[CosmeticSlot.Lightning] : 0);
            if (vis != null) vis.Stun = StunKind.Zapped;
        }

        void FixedUpdate()
        {
            if (gone) return;
            if (target == null)
            {
                // your own runner sets it off (practice: you)
                foreach (var r in FindObjectsByType<RunnerController>(FindObjectsSortMode.None))
                    if (r != null && r.isLocalPlayer && r.IsRunning && !r.IsDead && r.transform.position.x > chairX + WakeAfter) { Wake(r); break; }
                return;
            }
            var t = target;
            float x = t.transform.position.x;
            if (t.Finished || !t.IsRunning || t.IsDead || px > endX) { if (t.Finished) Vanish(); return; }
            // sent back (second life): it drops back as far, and never starts right on top of you
            if (x < lastX - 2f) px = Mathf.Min(px - (lastX - x), x - ShieldPush);
            lastX = x;
            float now = Time.time, dt = Time.fixedDeltaTime;
            if (now >= stunUntil)
            {
                if (vis != null && vis.Stun != StunKind.None) vis.Stun = StunKind.None;
                float prev = px;
                px += (t.level.SpeedAt(t.level.DistanceOf(px)) + Faster) * dt;
                // your soap on the floor: it slips on it
                foreach (var s in Soap.All)
                    if (s != null && s.Landed && !s.Used && s.X > prev && s.X <= px)
                    {
                        Soap.Remove(s.Id);
                        stunUntil = now + SlipStun;
                        if (vis != null) vis.Stun = StunKind.Slipped;
                        break;
                    }
            }
            if (px + Reach >= x - 0.3f)
            {
                bool shield = t.HasShield;
                t.CaughtBy("spirit");
                if (shield) px = x - ShieldPush;   // the shield throws it back
            }
            // its flames when it's close
            if (t.isLocalPlayer && x - px < HearFrom && now >= nextRoar)
            {
                float k = 1f - Mathf.Clamp01((x - px) / HearFrom);
                AudioManager.Play(Sfx.DmGoFlames, Mathf.Lerp(0.25f, 0.95f, k), Mathf.Lerp(0.7f, 0.85f, k));
                nextRoar = now + Mathf.Lerp(1.6f, 0.8f, k);
            }
        }

        void Wake(RunnerController r)
        {
            target = r;
            chasing = true;
            px = chairX;
            lastX = r.transform.position.x;
            if (book != null) book.gameObject.SetActive(false);
            if (vis != null) { vis.Frozen = StickmanVisual.FrozenPose.None; vis.HoldBook = true; }
            Particles.Burst(mage.position, Cosmetics.DarkLight, 30, 6f, 0.35f, 0.7f, Particles.Tex.Spark);
            if (r.isLocalPlayer) AudioManager.Play(Sfx.DmGoFlames, 0.9f, 0.75f);
        }

        void Vanish()
        {
            gone = true;
            if (mage == null) return;
            Particles.Burst(mage.position, Cosmetics.DarkLight, 30, 6f, 0.35f, 0.7f, Particles.Tex.Spark);
            mage.gameObject.SetActive(false);
        }

        void Update()
        {
            if (mage == null || gone) return;
            if (!chasing)
            {
                // reading on its chair, turning a page now and then
                mage.position = new Vector3(chairX + 0.1f, floorTop + 1.95f, 0f);   // (on the seat: the sitting pose has its hip 0.75 m below its centre)
                if (vis != null) vis.SetState(true, 0f, false);
                if (book != null) book.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 0.9f) * 4f);
                return;
            }
            // floating after you, three times your size, on its dark flames
            mage.localScale = Vector3.Lerp(mage.localScale, new Vector3(3f, 3f, 1f), 1f - Mathf.Exp(-Time.deltaTime * 3f));
            mage.position = new Vector3(px, floorTop + 2.9f + Mathf.Sin(Time.time * 2f) * 0.25f, 0f);
            if (vis != null) vis.SetState(false, 12f, true);
        }
    }
}
