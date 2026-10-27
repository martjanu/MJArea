using System.Collections.Generic;
using System;
using UnityEngine;

namespace MJArena
{
    // Mystery box effects on the runner: shield, double jump, teleport, second life, speed boost, freeze, fog.
    public partial class RunnerController
    {
        // ---- mystery box effects ----
        public BoxEffect Effect { get; private set; }
        public float EffectSecondsLeft { get { return Mathf.Max(0f, effectUntil - Time.time); } }
        /// <summary>Boxes opened this run.</summary>
        public int BoxesTaken { get; private set; }
        /// <summary>Fired when this runner opens a box (with what it got).</summary>
        public event System.Action<BoxEffect> BoxTaken;
        /// <summary>Fired when SECOND LIFE saved this runner.</summary>
        public event System.Action<BoxEffect> Saved;
        float effectUntil;
        bool airJumpUsed;
        float reviveGraceUntil = -10f;   // second life: a moment to get going again
        // FREEZE: taken -> stuck in ice from the next landing for FreezeSeconds
        float frozenUntil = -10f;
        bool frozen, cracked;
        GameObject ice;
        /// <summary>Stuck in the ice block right now (speed 0, can't jump).</summary>
        public bool IsFrozen { get { return frozen; } }
        float shieldGraceUntil = -10f;
        readonly HashSet<Collider2D> shieldedFrom = new HashSet<Collider2D>();
        LineRenderer shieldBubble;

        // ---- sprint boxes: lightning, soap, loser boost ----
        /// <summary>Knocked out for a moment: struck (no running, no jumping), slipped (same), or jolted by a
        /// strike nearby (just slower).</summary>
        public StunKind Stun { get; private set; }
        float stunUntil = -10f;
        /// <summary>Can't run or jump right now (struck by lightning or slipped on soap).</summary>
        public bool IsStunned { get { return Stun == StunKind.Zapped || Stun == StunKind.Slipped; } }
        /// <summary>Fired when this runner is struck, slips or is jolted.</summary>
        public event System.Action<StunKind> Stunned;
        float loserFactor = 1f;
        /// <summary>LOSER BOOST: how much faster (percent), set when the box was opened.</summary>
        public int LoserBonusPercent { get { return Mathf.RoundToInt((loserFactor - 1f) * 100f); } }

        /// <summary>A runner opened LIGHTNING: whoever runs the race (bot match / online match) picks the
        /// victims. Static, because the strike is about the other runners, not this one.</summary>
        public static event System.Action<RunnerController> LightningCast;
        /// <summary>A runner opened PINK SOAP: put it on the track at this distance (and tell the others online).</summary>
        public static event System.Action<RunnerController, float> SoapDropped;
        /// <summary>How far the leader of the race is (for LOSER BOOST). Set by whoever runs the race.</summary>
        public static System.Func<RunnerController, float> LeaderDistanceOf;

        /// <summary>On the flat straight (a sprint, the last 500 m of the full track, the tie-break): boxes come
        /// from the sprint set, with their shorter, sharper effects.</summary>
        bool Sprint { get { return level != null && level.OnStraight(Distance); } }
        // fixed when the effect starts, so crossing onto the straight mid-effect changes nothing
        float effectTotal = BoxEffects.EffectSeconds, boostFactor = 1f;

        // ---------- mystery box effects ----------

        static bool IsTimed(BoxEffect e) { return e != BoxEffect.None && e != BoxEffect.Teleport; }

        /// <summary>How much of the current effect is left: 1 = just taken, 0 = over.</summary>
        public float EffectFraction { get { return Effect == BoxEffect.None ? 0f : Mathf.Clamp01(EffectSecondsLeft / EffectTotalSeconds); } }
        /// <summary>How long the current effect lasts in all.</summary>
        public float EffectTotalSeconds { get { return effectTotal; } }

        /// <summary>Speed from the current effect (SPEED BOOST, LOSER BOOST).</summary>
        float EffectSpeedFactor()
        {
            if (Effect == BoxEffect.SpeedBoost) return boostFactor;
            if (Effect == BoxEffect.LoserBoost) return loserFactor;
            return 1f;
        }

        /// <summary>A box was opened: its effect replaces the previous one. Boxes give no points.</summary>
        public void OpenBox(BoxEffect e)
        {
            BoxesTaken++;
            ApplyEffect(e);
        }

        /// <summary>Gives this runner an effect; the new effect replaces the old one.</summary>
        public void ApplyEffect(BoxEffect e)
        {
            // a SHIELD takes the FREEZE instead: no ice, and the shield is used up
            if (e == BoxEffect.Freeze && Effect == BoxEffect.Shield)
            {
                BreakShield();
                if (Saved != null) Saved(BoxEffect.Shield);
                return;
            }
            Effect = BoxEffect.None;
            effectUntil = 0f;
            effectTotal = BoxEffects.Seconds(e, Sprint);
            boostFactor = BoxEffects.SpeedBoostFactor(Sprint);
            switch (e)
            {
                case BoxEffect.Shield:
                case BoxEffect.SecondLife:
                case BoxEffect.Fog: Effect = e; effectUntil = Time.time + BoxEffects.EffectSeconds; break;   // 30 s (or until used)
                case BoxEffect.DoubleJump: Effect = e; effectUntil = Time.time + BoxEffects.EffectSeconds; airJumpUsed = false; break;
                case BoxEffect.SpeedBoost: Effect = e; effectUntil = Time.time + effectTotal; break;
                case BoxEffect.Freeze: Effect = e; effectUntil = Time.time + effectTotal; break;   // starts counting when you land
                case BoxEffect.LoserBoost:
                {
                    // +10% for every full 75 m behind the leader, fixed for its 10 seconds (no cap)
                    float leader = LeaderDistanceOf != null ? LeaderDistanceOf(this) : Distance;
                    float behind = Mathf.Max(0f, leader - Distance);
                    loserFactor = 1f + BoxEffects.LoserStep * Mathf.Floor(behind / BoxEffects.LoserMeters);
                    Effect = e; effectUntil = Time.time + BoxEffects.LoserSeconds;
                    break;
                }
                case BoxEffect.Lightning:   // instant: strikes the others
                    if (LightningCast != null) LightningCast(this);
                    break;
                case BoxEffect.Soap:        // instant: thrown ahead, for the rivals in front (or coming up behind)
                    if (SoapDropped != null)
                        SoapDropped(this, Mathf.Min(Distance + BoxEffects.SoapAhead, level != null ? level.FinishDistance - 3f : Distance + BoxEffects.SoapAhead));
                    break;
                case BoxEffect.Teleport:
                    if (!Teleport(BoxEffects.TeleportMeters))
                    {
                        // nowhere safe to land right now: the box gives something else instead
                        ApplyEffect(BoxEffects.RandomExcept(BoxEffect.Teleport, Sprint));
                        return;
                    }
                    break;
            }
            if (isLocalPlayer) AudioManager.Play(BoxEffects.SoundOf(e));
            UpdateShieldVisual();
            if (BoxTaken != null) BoxTaken(e);
        }

        // ---------- FREEZE ----------

        void UpdateFreeze()
        {
            if (Effect != BoxEffect.Freeze)
            {
                if (frozen) ClearIce();
                return;
            }
            if (!frozen)
            {
                if (!IsGrounded || !IsRunning) { effectUntil = Time.time + EffectTotalSeconds; return; }   // waiting to land
                MakeIce();
                frozen = true; cracked = false;
                frozenUntil = Time.time + EffectTotalSeconds;
                effectUntil = frozenUntil;
                Sound(Sfx.FxFreeze);
                return;
            }
            float left = frozenUntil - Time.time;
            if (!cracked && left <= 1f)   // cracks a second before it breaks
            {
                cracked = true;
                Sound(Sfx.FxCrack);
                if (ice != null)
                {
                    foreach (var sr in ice.GetComponentsInChildren<SpriteRenderer>()) sr.color = new Color(sr.color.r, sr.color.g, sr.color.b, sr.color.a * 0.6f);
                    var cc = NeonDraw.Hdr(Color.white, 2.2f);   // a bright crack across the block
                    NeonDraw.Line(ice.transform, "Crack", cc, 0.035f, false,
                        new[] { new Vector3(-0.7f, 0.95f), new Vector3(-0.2f, 0.4f), new Vector3(0.15f, 0.5f), new Vector3(0.1f, -0.2f), new Vector3(0.45f, -0.6f), new Vector3(0.3f, -1.05f) }, 24);
                }
            }
            if (left <= 0f) Thaw();
        }

        /// <summary>The ice block bursts (time's up, or a lightning strike) and we run on.</summary>
        void Thaw()
        {
            Effect = BoxEffect.None;
            if (frozen)
            {
                Explosion.Spawn(transform.position, BoxEffects.ColorOf(BoxEffect.Freeze), 2.2f, 0.45f);
                IceShards.Spawn(transform.position, level);   // the block bursts into shards that stay on the ground
                Sound(Sfx.FxThaw);
            }
            ClearIce();
        }

        // ---------- stuns (sprint boxes) ----------

        bool CanBeHit { get { return IsRunning && !IsDead && !Finished; } }

        /// <summary>
        /// Struck by LIGHTNING: 1 s stun, and the strike burns away whatever effect we had. A SHIELD takes the
        /// hit instead (and is gone). In ice, the strike shatters the ice: free at once, no stun.
        /// </summary>
        public void Zap()
        {
            if (!CanBeHit || Stun == StunKind.Zapped) return;   // already struck: a second strike doesn't start it over
            if (Effect == BoxEffect.Shield) { BreakShield(); return; }
            if (Effect == BoxEffect.Freeze) { Thaw(); return; }
            Effect = BoxEffect.None;
            UpdateShieldVisual();
            StartStun(StunKind.Zapped);
        }

        /// <summary>Stepped on SOAP: 1 s on the ground (the effect we have stays). A SHIELD takes it instead.</summary>
        public void Slip()
        {
            if (!CanBeHit) return;
            if (Effect == BoxEffect.Shield) { BreakShield(); return; }
            StartStun(StunKind.Slipped);
        }

        /// <summary>A lightning strike just next to us: 20% slower for a second. A SHIELD keeps it off (and stays).</summary>
        public void Jolt()
        {
            if (!CanBeHit || Effect == BoxEffect.Shield || IsStunned || frozen) return;
            StartStun(StunKind.Jolted);
        }

        void StartStun(StunKind kind)
        {
            Stun = kind;
            stunUntil = Time.time + BoxEffects.StunSeconds;
            if (kind != StunKind.Jolted) lastJumpPressedTime = -10f;
            Sound(kind == StunKind.Slipped ? Sfx.FxThaw : Sfx.FxCrack);
            if (Stunned != null) Stunned(kind);
        }

        void UpdateStun()
        {
            if (Stun != StunKind.None && Time.time >= stunUntil) Stun = StunKind.None;
        }

        void ClearStun()
        {
            Stun = StunKind.None;
            stunUntil = -10f;
        }

        void BreakShield()
        {
            Effect = BoxEffect.None;
            shieldGraceUntil = Time.time + 0.5f;
            Explosion.Spawn(transform.position, BoxEffects.ColorOf(BoxEffect.Shield), 1.8f, 0.4f);
            if (isLocalPlayer) AudioManager.Play(Sfx.FxShield, 0.8f, 0.7f);
            UpdateShieldVisual();
        }

        void MakeIce()
        {
            ClearIce();
            ice = new GameObject("Ice");
            ice.transform.SetParent(transform, false);
            var c = BoxEffects.ColorOf(BoxEffect.Freeze);
            NeonDraw.Fill(ice.transform, "Fill", new Vector2(0f, 0.05f), new Vector2(1.5f, 2.2f), new Color(c.r, c.g, c.b, 0.28f), 15);
            NeonDraw.Line(ice.transform, "Edge", NeonDraw.Hdr(c, 2f), 0.07f, true, NeonDraw.RectPoints(new Vector2(0f, 0.05f), new Vector2(1.5f, 2.2f)), 23);
            // a few frost lines inside
            NeonDraw.Line(ice.transform, "Frost", NeonDraw.Hdr(c, 1.6f, 0.7f), 0.03f, false,
                new[] { new Vector3(-0.55f, 0.9f), new Vector3(-0.2f, 0.3f), new Vector3(-0.45f, -0.4f) }, 23);
            NeonDraw.Line(ice.transform, "Frost2", NeonDraw.Hdr(c, 1.6f, 0.7f), 0.03f, false,
                new[] { new Vector3(0.5f, 0.7f), new Vector3(0.25f, 0.0f), new Vector3(0.5f, -0.8f) }, 23);
        }

        void ClearIce()
        {
            frozen = false; cracked = false;
            if (ice != null) { Destroy(ice); ice = null; }
        }

        /// <summary>Second life: instead of dying, come back a bit behind on safe ground.</summary>
        bool Revive()
        {
            if (level == null) return false;
            float x = transform.position.x;
            // come back about a second before the obstacle that got us (so it can be done again);
            // fallback: safe ground ~10 m behind
            Vector3 spot = Vector3.zero;
            bool found = level.RespawnSpotFor(x, out spot);
            for (float back = BoxEffects.SecondLifeBack; back <= BoxEffects.SecondLifeBack + 12f && !found; back += 1.5f)
                found = level.FindSafeSpot(x - back, 1.5f, out spot) && spot.x < x - 3f;
            if (!found && !level.FindSafeSpot(x - BoxEffects.SecondLifeBack, BoxEffects.SecondLifeBack + 8f, out spot)) return false;
            // everything from there on works for us again (doors shut, platforms whole, orbs unused)
            foreach (var sw in TrackSwitch.All) if (sw != null && sw.transform.position.x > spot.x - 0.5f) sw.ResetFor(this);
            foreach (var orb in level.GetComponentsInChildren<JumpOrb>()) if (orb.transform.position.x > spot.x) orb.ResetFor(this);
            shieldedFrom.Clear();
            Effect = BoxEffect.None;
            Explosion.Spawn(transform.position, BoxEffects.ColorOf(BoxEffect.SecondLife), 1.8f, 0.4f);
            PlaceAt(spot);
            reviveGraceUntil = Time.time + 1f;
            Explosion.Spawn(spot, BoxEffects.ColorOf(BoxEffect.SecondLife), 2.4f, 0.6f);
            Sound(Sfx.FxRevive);
            if (visual != null) visual.ResetVisual();
            if (Saved != null) Saved(BoxEffect.SecondLife);
            return true;
        }

        float placedAtStep = -1f;
        /// <summary>Moved by PlaceAt during this physics step. Triggers and contacts still queued for this step
        /// belong to where we were (e.g. the gravity gate next to the spikes that killed us) - they're ignored,
        /// or they would flip us upside down at the respawn spot.</summary>
        bool JustPlaced { get { return Time.fixedTime <= placedAtStep; } }

        /// <summary>Puts the runner on a spot mid-run (teleport, second life), upright and running.</summary>
        void PlaceAt(Vector3 spot)
        {
            placedAtStep = Time.fixedTime;
            SetGravity(1f, false);
            transform.position = spot;
            rb.position = spot;
            rb.linearVelocity = new Vector2(CurrentSpeed, 0f);
            currentOrb = null;
            windCount = 0;
            canCutJump = false;
            lastJumpPressedTime = -10f;
        }

        /// <summary>Badge above the head showing the current effect (everyone: you, bots).</summary>
        void UpdateBadge()
        {
            bool on = IsRunning && !IsDead && !IsHidden && Effect != BoxEffect.None;
            if (on && badge == null) badge = EffectBadge.Create(transform);
            if (badge != null) badge.Show(on ? Effect : BoxEffect.None, EffectFraction, GravityDir < 0f, EffectTotalSeconds);
        }
        EffectBadge badge;

        void OnDestroy() { if (badge != null) Destroy(badge.gameObject); }


        /// <summary>Shield: survive one hit by a hazard or a closed door. Returns true if the hit is ignored.</summary>
        bool ShieldBlocks(Collider2D col)
        {
            bool grace = Time.time < shieldGraceUntil || shieldedFrom.Contains(col);
            if (!grace && Effect != BoxEffect.Shield) return false;
            if (!grace) BreakShield();   // (its 0.5 s grace: the rest of the same spike strip / saw doesn't count)
            shieldedFrom.Add(col);
            if (!col.isTrigger && Collider != null) Physics2D.IgnoreCollision(Collider, col);
            return true;
        }

        bool Teleport(float meters)
        {
            if (level == null) return false;
            Vector3 from = transform.position;
            Vector3 spot;
            if (!level.FindSafeSpot(from.x + meters, 18f, out spot)) return false;
            Explosion.Spawn(from, new Color(1f, 0.4f, 0.9f), 1.6f, 0.4f);
            PlaceAt(spot);
            Explosion.Spawn(spot, new Color(1f, 0.4f, 0.9f), 1.6f, 0.4f);
            return true;
        }

        void UpdateShieldVisual()
        {
            bool on = Effect == BoxEffect.Shield;
            if (on && shieldBubble == null)
            {
                shieldBubble = NeonDraw.Line(transform, "ShieldBubble", NeonDraw.Hdr(new Color(0.5f, 0.9f, 1f), 1.8f, 0.8f), 0.06f, true,
                    NeonDraw.CirclePoints(new Vector2(0f, 0.1f), 1.25f, 28), 22);
            }
            if (shieldBubble != null && shieldBubble.gameObject.activeSelf != on) shieldBubble.gameObject.SetActive(on);
        }
    }
}
