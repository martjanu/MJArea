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
        readonly LineRenderer[] shieldRings = new LineRenderer[BoxEffects.MaxShields];
        /// <summary>SHIELD is a layer of its own: it stays when you open other boxes and works alongside
        /// whatever effect you have. Shields stack (up to MaxShields, one bubble each); every hit takes one,
        /// and each new shield starts the 30 seconds again for all of them.</summary>
        public int ShieldLayers { get; private set; }
        public bool HasShield { get { return ShieldLayers > 0; } }
        float shieldUntil;
        public float ShieldSecondsLeft { get { return HasShield ? Mathf.Max(0f, shieldUntil - Time.time) : 0f; } }

        // ---- sprint boxes: lightning, soap, loser boost ----
        /// <summary>Knocked out for a moment: struck (no running, no jumping), slipped (same), or jolted by a
        /// strike nearby (just slower).</summary>
        public StunKind Stun { get { return hardStun != StunKind.None ? hardStun : (jolts.Count > 0 ? StunKind.Jolted : StunKind.None); } }
        StunKind hardStun;
        float stunUntil = -10f;
        // one entry per lightning strike close by, each slowing us for its own second; they add up
        readonly List<float> jolts = new List<float>();
        /// <summary>Can't run or jump right now (struck by lightning or slipped on soap).</summary>
        public bool IsStunned { get { return hardStun == StunKind.Zapped || hardStun == StunKind.Slipped; } }
        /// <summary>Speed left after the strikes close by: -20% for each one still on.</summary>
        float JoltFactor { get { return Mathf.Max(0.2f, 1f - BoxEffects.SplashSlowStep * jolts.Count); } }
        /// <summary>Fired when this runner is struck, slips or is jolted.</summary>
        public event System.Action<StunKind> Stunned;
        float loserFactor = 1f;
        bool loserActive;   // were 75% of the rivals ahead when the box was opened?
        /// <summary>LOSER BOOST: how much faster right now (percent).</summary>
        public int LoserBonusPercent { get { return Mathf.RoundToInt((loserFactor - 1f) * 100f); } }

        /// <summary>A runner opened LIGHTNING: whoever runs the race (bot match / online match) picks the
        /// victims. Static, because the strike is about the other runners, not this one.</summary>
        public static event System.Action<RunnerController> LightningCast;
        /// <summary>A runner opened PINK SOAP: put it on the track at this distance (and tell the others online).</summary>
        public static event System.Action<RunnerController, float> SoapDropped;
        /// <summary>Counts the rivals of a runner still in the race (running or finished, not crashed) and
        /// returns how many of them are ahead of it.</summary>
        public delegate int RaceCount(RunnerController r, out int rivals);
        /// <summary>For LOSER BOOST. Set by whoever runs the race.</summary>
        public static RaceCount RunnersAheadOf;

        /// <summary>On the flat straight (a sprint, the last 500 m of the full track, the tie-break): boxes come
        /// from the sprint set, with their shorter, sharper effects.</summary>
        bool Sprint { get { return level != null && level.OnStraight(Distance); } }
        // fixed when the effect starts, so crossing onto the straight mid-effect changes nothing
        float effectTotal = BoxEffects.EffectSeconds, boostFactor = 1f;

        // ---------- mystery box effects ----------

        static bool IsTimed(BoxEffect e) { return e != BoxEffect.None && e != BoxEffect.Teleport; }

        /// <summary>What the badge above the head shows: the effect, or the shield when that's all we have.</summary>
        public BoxEffect BadgeEffect { get { return Effect != BoxEffect.None ? Effect : (HasShield ? BoxEffect.Shield : BoxEffect.None); } }
        public float BadgeFraction
        {
            get { return Effect != BoxEffect.None ? EffectFraction : (HasShield ? Mathf.Clamp01(ShieldSecondsLeft / BoxEffects.EffectSeconds) : 0f); }
        }
        public float BadgeTotalSeconds { get { return Effect != BoxEffect.None ? EffectTotalSeconds : BoxEffects.EffectSeconds; } }

        /// <summary>How much of the current effect is left: 1 = just taken, 0 = over.</summary>
        public float EffectFraction { get { return Effect == BoxEffect.None ? 0f : Mathf.Clamp01(EffectSecondsLeft / EffectTotalSeconds); } }
        /// <summary>How long the current effect lasts in all.</summary>
        public float EffectTotalSeconds { get { return effectTotal; } }

        /// <summary>Speed from the current effect (SPEED BOOST, LOSER BOOST).</summary>
        float EffectSpeedFactor()
        {
            if (Effect == BoxEffect.SpeedBoost) return boostFactor;
            if (Effect == BoxEffect.LoserBoost) { UpdateLoserFactor(); return loserFactor; }
            return 1f;
        }

        /// <summary>LOSER BOOST: +20% for every runner ahead of you, counted all the time, so each one you pass
        /// takes 20% off (down to +0% once you lead). It only switches on for real losers: at least 75% of the
        /// rivals still in the race must be ahead when the box is opened - after that it lasts the full time.</summary>
        void UpdateLoserFactor(bool opening = false)
        {
            int rivals = 0;
            int ahead = RunnersAheadOf != null ? RunnersAheadOf(this, out rivals) : 0;
            if (opening) loserActive = rivals > 0 && ahead >= BoxEffects.LoserShare * rivals - 0.001f;
            loserFactor = loserActive ? 1f + BoxEffects.LoserStep * ahead : 1f;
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
            if (e == BoxEffect.Freeze && HasShield)
            {
                BreakShield();
                if (Saved != null) Saved(BoxEffect.Shield);
                return;
            }
            // SHIELD goes on top of whatever we have (and a later box doesn't take it away)
            if (e == BoxEffect.Shield)
            {
                ShieldLayers = Mathf.Min(ShieldLayers + 1, BoxEffects.MaxShields);
                shieldUntil = Time.time + BoxEffects.EffectSeconds;
                if (isLocalPlayer) AudioManager.Play(BoxEffects.SoundOf(e));
                UpdateShieldVisual();
                if (BoxTaken != null) BoxTaken(e);
                return;
            }
            Effect = BoxEffect.None;
            effectUntil = 0f;
            effectTotal = BoxEffects.Seconds(e, Sprint);
            boostFactor = BoxEffects.SpeedBoostFactor(Sprint);
            switch (e)
            {
                case BoxEffect.SecondLife:
                case BoxEffect.Fog: Effect = e; effectUntil = Time.time + BoxEffects.EffectSeconds; break;   // 30 s (or until used)
                case BoxEffect.DoubleJump: Effect = e; effectUntil = Time.time + BoxEffects.EffectSeconds; airJumpUsed = false; break;
                case BoxEffect.SpeedBoost: Effect = e; effectUntil = Time.time + effectTotal; break;
                case BoxEffect.Freeze: Effect = e; effectUntil = Time.time + effectTotal; break;   // starts counting when you land
                case BoxEffect.LoserBoost:
                    // only if 75% of the rivals are ahead right now; then +20% per runner ahead (no cap), recounted while it lasts
                    UpdateLoserFactor(true);
                    Effect = e; effectUntil = Time.time + BoxEffects.LoserSeconds;
                    break;
                case BoxEffect.Lightning:   // instant: strikes the others
                    if (LightningCast != null) LightningCast(this);
                    break;
                case BoxEffect.Soap:        // instant: thrown somewhere ahead, for the rivals in front (or coming up behind)
                    if (SoapDropped != null)
                    {
                        float at = Distance + UnityEngine.Random.Range(BoxEffects.SoapMinAhead, BoxEffects.SoapMaxAhead);
                        if (level != null) at = Mathf.Min(at, level.FinishDistance - 3f);
                        SoapDropped(this, at);   // online the thrower picks the spot and sends it, so it's the same for all
                    }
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
                IceShards.Spawn(transform.position, level);   // the block bursts into shards (gone after 2 s)
                Sound(Sfx.FxThaw);
            }
            ClearIce();
        }

        // ---------- stuns (sprint boxes) ----------

        bool CanBeHit { get { return IsRunning && !IsDead && !Finished; } }

        /// <summary>
        /// Struck by LIGHTNING: 1 s stun (the effect we have stays). A SHIELD takes the hit instead (and is gone).
        /// In ice, the strike shatters the ice: free at once, no stun.
        /// </summary>
        public void Zap()
        {
            if (!CanBeHit || hardStun == StunKind.Zapped) return;   // already struck: a second strike doesn't start it over
            if (HasShield) { BreakShield(); return; }
            if (Effect == BoxEffect.Freeze) { Thaw(); return; }
            StartStun(StunKind.Zapped);
        }

        /// <summary>Stepped on SOAP: 1 s on the ground (the effect we have stays). A SHIELD takes it instead.</summary>
        public void Slip()
        {
            if (!CanBeHit) return;
            if (HasShield) { BreakShield(); return; }
            StartStun(StunKind.Slipped);
        }

        /// <summary>A lightning strike just next to us: 20% slower for a second. Several add up (-20% each, each
        /// for its own second). A SHIELD doesn't keep it off - and isn't used up by it.</summary>
        public void Jolt()
        {
            if (!CanBeHit) return;
            jolts.Add(Time.time + BoxEffects.StunSeconds);
            Sound(Sfx.FxCrack);
            if (Stunned != null) Stunned(StunKind.Jolted);
        }

        void StartStun(StunKind kind)
        {
            hardStun = kind;
            stunUntil = Time.time + BoxEffects.StunSeconds;
            lastJumpPressedTime = -10f;
            Sound(kind == StunKind.Slipped ? Sfx.FxThaw : Sfx.FxCrack);
            if (Stunned != null) Stunned(kind);
        }

        void UpdateStun()
        {
            if (hardStun != StunKind.None && Time.time >= stunUntil) hardStun = StunKind.None;
            for (int i = jolts.Count - 1; i >= 0; i--) if (Time.time >= jolts[i]) jolts.RemoveAt(i);
            if (HasShield && Time.time >= shieldUntil) { ShieldLayers = 0; UpdateShieldVisual(); }   // the shields' 30 s are up
        }

        void ClearStun()
        {
            hardStun = StunKind.None;
            stunUntil = -10f;
            jolts.Clear();
        }

        /// <summary>No shield any more (crash, finish, a new run) - without the "broken" burst.</summary>
        void DropShield()
        {
            ShieldLayers = 0;
            UpdateShieldVisual();
        }

        /// <summary>A hit takes one shield; the ones under it stay.</summary>
        void BreakShield()
        {
            ShieldLayers = Mathf.Max(0, ShieldLayers - 1);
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
            bool on = IsRunning && !IsDead && !IsHidden && BadgeEffect != BoxEffect.None;
            if (on && badge == null) badge = EffectBadge.Create(transform);
            if (badge != null) badge.Show(on ? BadgeEffect : BoxEffect.None, BadgeFraction, GravityDir < 0f, BadgeTotalSeconds);
        }
        EffectBadge badge;

        void OnDestroy() { if (badge != null) Destroy(badge.gameObject); }


        /// <summary>Shield: survive one hit by a hazard or a closed door. Returns true if the hit is ignored.</summary>
        bool ShieldBlocks(Collider2D col)
        {
            bool grace = Time.time < shieldGraceUntil || shieldedFrom.Contains(col);
            if (!grace && !HasShield) return false;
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
            ShowShieldRings(transform, shieldRings, ShieldLayers, BoxEffects.ColorOf(BoxEffect.Shield));
        }

        /// <summary>One bubble per shield around the stickman, each a little wider and fainter than the one
        /// inside it (shared with the ghosts of other players).</summary>
        public static void ShowShieldRings(Transform parent, LineRenderer[] rings, int layers, Color c)
        {
            for (int i = 0; i < rings.Length; i++)
            {
                bool on = i < layers;
                if (on && rings[i] == null)
                    rings[i] = NeonDraw.Line(parent, "ShieldBubble" + (i + 1), NeonDraw.Hdr(c, 1.8f, 0.8f - 0.15f * i), 0.06f - 0.01f * i, true,
                        NeonDraw.CirclePoints(new Vector2(0f, 0.1f), 1.25f + 0.22f * i, 28 + 4 * i), 22);
                if (rings[i] != null && rings[i].gameObject.activeSelf != on) rings[i].gameObject.SetActive(on);
            }
        }
    }
}
