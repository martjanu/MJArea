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
        FreezeProp ice;   // what we're stuck in (in our FREEZE style)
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
        public bool IsStunned { get { return hardStun != StunKind.None; } }
        /// <summary>Speed left after the strikes close by: -20% for each one still on.</summary>
        float JoltFactor { get { return Mathf.Max(0.2f, 1f - BoxEffects.SplashSlowStep * jolts.Count); } }
        /// <summary>Fired when this runner is struck, slips or is jolted.</summary>
        public event System.Action<StunKind> Stunned;
        /// <summary>A box's sound - a full unique set has its own SPEED BOOST and LOSER BOOST (when those files exist).</summary>
        Sfx BoostSound(BoxEffect e)
        {
            var set = Outfit != null ? Cosmetics.FullSet(Outfit.look) : Cosmetics.SecretSet.None;
            Sfx own = Sfx.FxBoost;
            if (e == BoxEffect.SpeedBoost && set != Cosmetics.SecretSet.None) own = set == Cosmetics.SecretSet.DarkMage ? Sfx.DmSpeed : Sfx.SpSpeed;
            else if (e == BoxEffect.LoserBoost && set != Cosmetics.SecretSet.None) own = set == Cosmetics.SecretSet.DarkMage ? Sfx.DmLoser : Sfx.SpLoser;
            else return BoxEffects.SoundOf(e);
            return AudioManager.Has(own) ? own : BoxEffects.SoundOf(e);
        }

        /// <summary>How many double jumps / second lives so far (sent to the other players, who play the effect when it changes).</summary>
        public int AirJumps { get; private set; }
        public int Revives { get; private set; }
        float loserFactor = 1f;
        bool loserActive;   // did the runner qualify when the box was opened?
        float loserStep;    // +200% / rivals at opening, kept for the whole boost
        /// <summary>LOSER BOOST: how much faster right now (percent).</summary>
        public int LoserBonusPercent { get { return Mathf.RoundToInt((loserFactor - 1f) * 100f); } }

        /// <summary>A runner opened LIGHTNING: whoever runs the race (bot match / online match) picks the
        /// victims. Static, because the strike is about the other runners, not this one.</summary>
        public static event System.Action<RunnerController> LightningCast;
        /// <summary>A runner opened PINK SOAP: put it on the track at this distance (and tell the others online).</summary>
        public static event System.Action<RunnerController, float> SoapDropped;
        /// <summary>Counts the rivals of a runner still in the race (running or finished, not crashed) and
        /// returns how many of them are ahead of it; `leader` = how far the front-most of them is (finished = the line).</summary>
        public delegate int RaceCount(RunnerController r, out int rivals, out float leader);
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

        /// <summary>Speed from the current effect (SPEED BOOST, LOSER BOOST), times the SOAP speed below.</summary>
        float EffectSpeedFactor()
        {
            float f = 1f;
            if (Effect == BoxEffect.SpeedBoost) f = boostFactor;
            else if (Effect == BoxEffect.LoserBoost) { UpdateLoserFactor(); f = loserFactor; }
            return f * SoapSpeedFactor * StaminaFactor;
        }

        // ---------- MARATHON 10 KM: STAMINA and the kept SPEED BOOST (developer 2026-12-01) ----------

        /// <summary>STAMINA collected this run (+0.10..0.25 each, added up): faster until the finish; not an effect, so
        /// nothing takes it away.</summary>
        public float StaminaBonus { get; private set; }
        public float StaminaFactor { get { return 1f + StaminaBonus; } }
        public int StaminaPercent { get { return Mathf.RoundToInt(StaminaBonus * 100f); } }
        /// <summary>SPEED BOOSTs kept for later (marathon): fired all at once, one = x1.5, each more +0.5.</summary>
        public int KeptBoosts { get; private set; }
        /// <summary>The marathon SPEED BOOST was fired this run: later SPEED BOOST boxes do nothing.</summary>
        public bool BoostFired { get; private set; }
        /// <summary>The SPEED BOOST running now multiplies speed by this.</summary>
        public float CurrentBoostFactor { get { return boostFactor; } }
        public float KeptBoostFactor { get { return KeptBoosts > 0 ? BoxEffects.MarathonBoostBase + BoxEffects.MarathonBoostStep * GalaxyGain * (KeptBoosts - 1) : 1f; } }
        /// <summary>GALAXY RUN: a bot gets less from each box than a person (BotBrain.GalaxyBotGain); people get it all.</summary>
        float GalaxyGain { get { return input is BotBrain ? BotBrain.GalaxyBotGain : 1f; } }
        public bool CanFireBoost { get { return KeptBoosts > 0 && !BoostFired && IsRunning && !IsDead && !Finished; } }
        /// <summary>Fired when this runner fires its kept SPEED BOOST (the HUD flash, the sound).</summary>
        public event System.Action BoostLaunched;
        /// <summary>Is the marathon SPEED BOOST running right now (the big trail: `BoostTrail`).</summary>
        public bool MarathonBoosting { get { return level != null && level.IsMarathon && Effect == BoxEffect.SpeedBoost && EffectSecondsLeft > 0f; } }

        /// <summary>GALAXY RUN: BOOST pressed, the rider lies down on the board for `BoostArmSeconds` (no lane changes),
        /// then it goes off (developer 2026-12-01).</summary>
        public bool BoostArming { get { return boostArmUntil > 0f; } }
        float boostArmUntil;
        public const float BoostArmSeconds = 1f;

        /// <summary>Fires the kept SPEED BOOSTs (marathon): the rider lies down for a second, then one burst for 15 s
        /// with an explosion. Once a run.</summary>
        public bool FireBoost()
        {
            if (!CanFireBoost) return false;
            BoostFired = true;   // (the button goes; boost boxes taken while lying down still count)
            boostArmUntil = Time.time + BoostArmSeconds;
            Sound(Sfx.BoostCharge, 0.9f, 0.75f);
            return true;
        }

        void LaunchBoost()
        {
            boostArmUntil = 0f;
            if (IsDead || Finished || KeptBoosts <= 0) return;
            float factor = KeptBoostFactor;
            KeptBoosts = 0;
            BoostFired = true;
            Effect = BoxEffect.SpeedBoost;
            effectTotal = BoxEffects.MarathonBoostSeconds;
            effectUntil = Time.time + effectTotal;
            boostFactor = factor;
            Explosion.Spawn(transform.position + Vector3.up * 0.3f, BoxEffects.ColorOf(BoxEffect.SpeedBoost), 3.2f, 0.5f);
            Particles.Burst(transform.position + Vector3.up * 0.3f, new Color(1f, 0.6f, 0.2f), 40, 9f, 0.15f, 0.5f, Particles.Tex.Spark, 0f);
            Sound(Sfx.Explosion, 1f, 0.9f);
            if (isLocalPlayer) CameraFollow.Shake(0.35f, 0.25f);
            if (BoostLaunched != null) BoostLaunched();
        }

        /// <summary>PINK SOAP boxes opened this run on a SPRINT 1 KM track (the sprint mode and the tie-break sprint).
        /// Each one is +10 % speed until the run ends, with no limit, and nothing takes it away (developer 2026-11-29):
        /// it isn't an effect, so no box, strike or freeze touches it.</summary>
        public int SprintSoaps { get; private set; }

        /// <summary>LIGHTNING boxes opened this run. The first strikes BoxEffects.LightningTargets (3) rivals, each
        /// later one a rival more (developer 2026-11-29) - still only among the leading 80 %.</summary>
        public int LightningBoxes { get; private set; }
        public int LightningTargetsNow { get { return BoxEffects.LightningTargets + Mathf.Max(0, LightningBoxes - 1); } }
        public float SoapSpeedFactor { get { return 1f + BoxEffects.SoapSpeedStep * SprintSoaps; } }
        public int SoapSpeedPercent { get { return Mathf.RoundToInt(BoxEffects.SoapSpeedStep * 100f * SprintSoaps); } }

        /// <summary>LOSER BOOST: one step (+200% / the rivals at opening) for every runner ahead, counted all the time,
        /// so each one you pass takes a step off (down to +0% once you lead); the last place gets exactly +200%.
        /// It only switches on for real losers (`BoxEffects.LoserQualifies`) - after that it lasts the full time.
        /// It carries you up to the leader but never past: within LoserCatchUp metres of the front-most runner it gives
        /// +0%, and once the gap opens wider again it pushes again.</summary>
        void UpdateLoserFactor(bool opening = false)
        {
            int rivals = 0;
            float leader = Distance;
            int ahead = RunnersAheadOf != null ? RunnersAheadOf(this, out rivals, out leader) : 0;
            if (opening)
            {
                loserActive = BoxEffects.LoserQualifies(ahead, rivals);
                loserStep = rivals > 0 ? BoxEffects.LoserMax / rivals : 0f;
            }
            bool caughtUp = leader - Distance <= BoxEffects.LoserCatchUp;
            loserFactor = loserActive && !caughtUp ? 1f + loserStep * ahead : 1f;
        }

        /// <summary>Far enough behind for LOSER BOOST right now (`BoxEffects.LoserQualifies`).</summary>
        bool FarBehind()
        {
            int rivals = 0;
            float leader;
            int ahead = RunnersAheadOf != null ? RunnersAheadOf(this, out rivals, out leader) : 0;
            return BoxEffects.LoserQualifies(ahead, rivals);
        }

        /// <summary>
        /// What a box gives this runner: random, but no TELEPORT near the finish (no skipping it), and no FREEZE for a
        /// runner far enough behind to get LOSER BOOST on the straight (developer: being frozen there only buries you).
        /// </summary>
        public BoxEffect RollBox()
        {
            if (level != null && level.IsMarathon) return BoxEffects.RandomMarathon();   // the marathon: STAMINA or SPEED BOOST only
            bool loser = Sprint && FarBehind();
            for (int i = 0; i < 40; i++)
            {
                var e = BoxEffects.Random(Sprint);
                if (e == BoxEffect.Teleport && level != null && Distance >= level.NoTeleportFrom) continue;
                if (e == BoxEffect.Freeze && loser) continue;
                return e;
            }
            return BoxEffect.Shield;
        }

        /// <summary>FREEZE boxes opened on the straight this run (the third one on freezes the runners ahead instead).</summary>
        public int StraightFreezes { get; private set; }
        /// <summary>The box just opened was a FREEZE that froze the runners ahead (not us).</summary>
        public bool FrozeOthers { get; private set; }
        /// <summary>A runner's third (or later) FREEZE on the straight this run: whoever runs the race freezes every
        /// other runner still running (BotMatch.CastFreeze / MultiplayerGame.OnFreezeCast); a shield stops it.</summary>
        public static event System.Action<RunnerController> FreezeCast;
        /// <summary>Fired when a rival's ICE STORM froze this runner.</summary>
        public event System.Action IcedByRival;

        /// <summary>A box was opened: its effect replaces the previous one. Boxes give no points.
        /// On the straight the third FREEZE of a run (and every one after it) turns into an ICE STORM: every rival still
        /// running is frozen for 2 s (a shield takes it), and we keep running with whatever we had (developer 2026-11-28 / 12-01).</summary>
        /// <summary>What the last box opened gave (the ghost recorder shows its colour).</summary>
        public BoxEffect LastBoxEffect { get; private set; }

        public void OpenBox(BoxEffect e)
        {
            BoxesTaken++;
            LastBoxEffect = e;
            FrozeOthers = false;
            if (e == BoxEffect.Freeze && Sprint)
            {
                StraightFreezes++;
                if (StraightFreezes >= BoxEffects.FreezeOthersFrom)
                {
                    FrozeOthers = true;
                    if (FreezeCast != null) FreezeCast(this);
                    if (isLocalPlayer) AudioManager.Play(BoxEffects.SoundOf(BoxEffect.Freeze));
                    if (BoxTaken != null) BoxTaken(e);
                    return;
                }
            }
            ApplyEffect(e);
        }

        /// <summary>Caught by a rival's ICE STORM: stuck in ice for the straight's FREEZE time from the next landing
        /// (it replaces our effect, like a FREEZE box). A SHIELD takes it instead - one layer breaks, no ice
        /// (developer 2026-12-01, back from "shields don't help"); already in ice = nothing more.</summary>
        public void FreezeBy()
        {
            if (!CanBeHit || Effect == BoxEffect.Freeze) return;
            if (HasShield)
            {
                BreakShield();
                if (Saved != null) Saved(BoxEffect.Shield);   // "SHIELD BROKE - It stopped the freeze"
                return;
            }
            Effect = BoxEffect.Freeze;
            effectTotal = BoxEffects.SprintFreezeSeconds;
            effectUntil = Time.time + effectTotal;   // (counts from the landing, see UpdateFreeze)
            if (IcedByRival != null) IcedByRival();
        }

        /// <summary>Gives this runner an effect; the new effect replaces the old one.</summary>
        public void ApplyEffect(BoxEffect e)
        {
            if (e == BoxEffect.Stamina)
            {
                StaminaBonus += UnityEngine.Random.Range(BoxEffects.StaminaMin, BoxEffects.StaminaMax) * GalaxyGain;
                // its own heartbeat chime, a touch higher the more stamina you carry (a box every 25 m: kept quiet-ish)
                if (isLocalPlayer) AudioManager.Play(Sfx.Stamina, 1f, 1f + Mathf.Min(0.3f, StaminaBonus * 0.06f));
                if (BoxTaken != null) BoxTaken(e);
                return;
            }
            if (e == BoxEffect.SpeedBoost && level != null && level.IsMarathon)
            {
                if (!BoostFired || BoostArming) KeptBoosts++;   // kept for later (lying down for the launch: still counts)
                else if (MarathonBoosting) boostFactor += BoxEffects.MarathonBoostStep * GalaxyGain;   // during the boost: it grows (not longer, developer 2026-12-01)
                // (after the boost has run out, more do nothing)
                // its own charging sweep, higher with every boost kept; a dull, quiet one once the boost is spent
                if (isLocalPlayer) AudioManager.Play(Sfx.BoostCharge, BoostFired && !MarathonBoosting ? 0.35f : 1f, BoostFired && !MarathonBoosting ? 0.7f : 1f + Mathf.Min(0.4f, KeptBoosts * 0.008f));
                if (BoxTaken != null) BoxTaken(e);
                return;
            }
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
                if (isLocalPlayer) AudioManager.Play(Cosmetics.IsSpartan(CosmeticSlot.Shield, ShieldStyle) ? Sfx.SpShieldOn : BoxEffects.SoundOf(e));   // SPARTAN: a shield locks into the phalanx
                UpdateShieldVisual();
                if (BoxTaken != null) BoxTaken(e);
                return;
            }
            // SPEED BOOST and LOSER BOOST are one box: on the straight, a runner far behind (75% of the rivals ahead,
            // or the last place with 4 runners or fewer) gets the LOSER BOOST instead
            if (e == BoxEffect.SpeedBoost && Sprint && FarBehind()) e = BoxEffect.LoserBoost;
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
                    // (only reached by a SPEED BOOST of a runner far behind) a step per runner ahead, recounted while it lasts
                    UpdateLoserFactor(true);
                    Effect = e; effectUntil = Time.time + BoxEffects.LoserSeconds;
                    break;
                case BoxEffect.Lightning:   // instant: strikes the others (one more of them with every LIGHTNING this run)
                    LightningBoxes++;
                    if (LightningCast != null) LightningCast(this);
                    break;
                case BoxEffect.Soap:        // instant: thrown somewhere ahead, for the rivals in front (or coming up behind)
                    if (level != null && level.Kind == LevelGenerator.TrackKind.Sprint) SprintSoaps++;   // +10 % speed for the rest of the run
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
            if (isLocalPlayer) AudioManager.Play(BoostSound(e));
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
                int fz = Outfit != null ? Outfit.look[CosmeticSlot.Freeze] : 0;
                Sound(Cosmetics.IsDarkMage(CosmeticSlot.Freeze, fz) ? Sfx.DmLevitate : (Cosmetics.IsSpartan(CosmeticSlot.Freeze, fz) ? Sfx.SpFreezeStart : Sfx.FxFreeze));
                return;
            }
            float left = frozenUntil - Time.time;
            if (!cracked && left <= 1f)   // cracks a second before it breaks
            {
                cracked = true;
                Sound(Sfx.FxCrack);
                if (ice != null) ice.Crack(1f, 24);   // a bright crack across the ice; the other styles shake
            }
            if (left <= 0f) Thaw();
        }

        /// <summary>The ice block bursts (time's up, or a lightning strike) and we run on.</summary>
        void Thaw()
        {
            Effect = BoxEffect.None;
            if (frozen)
            {
                Explosion.Spawn(transform.position, ice != null ? ice.color : BoxEffects.ColorOf(BoxEffect.Freeze), 2.2f, 0.45f);
                if (ice != null) ice.Burst(level);   // the ice bursts into shards (gone after 2 s)
                Sound(Outfit != null && Cosmetics.IsSpartan(CosmeticSlot.Freeze, Outfit.look[CosmeticSlot.Freeze]) ? Sfx.SpFreezeEnd : Sfx.FxThaw);
            }
            ClearIce();
        }

        // ---------- stuns (sprint boxes) ----------

        bool CanBeHit { get { return IsRunning && !IsDead && !Finished; } }

        /// <summary>
        /// Struck by LIGHTNING: 1 s stun (the effect we have stays). A SHIELD takes the hit instead (and is gone).
        /// In ice, the strike shatters the ice: free at once, no stun.
        /// </summary>
        public void Zap(int lightningStyle = 0)
        {
            if (!CanBeHit || hardStun == StunKind.Zapped) return;   // already struck: a second strike doesn't start it over
            // in ice (a FREEZE box or a rival's ICE STORM): the strike shatters the ice and the shield stays (developer 2026-12-01)
            if (Effect == BoxEffect.Freeze) { Thaw(); return; }
            if (HasShield) { BreakShield(); return; }
            ShockStyle = lightningStyle;
            CursedByBook = false;
            StartStun(StunKind.Zapped);
        }

        /// <summary>The LIGHTNING style of the strike that shocked us (the sparks / stars / flames take its look).</summary>
        public int ShockStyle { get; private set; }

        /// <summary>Stepped on SOAP: 1 s on the ground (the effect we have stays). A SHIELD takes it instead.
        /// A unique set's soap has its own fall (cursed by the DARK MAGE book, surfing the SPARTAN shield).</summary>
        public void Slip(int soapStyle = 0)
        {
            if (!CanBeHit) return;
            CursedByBook = false;
            if (HasShield) { BreakShield(); return; }
            StartStun(SlipKind(soapStyle));
        }

        public static StunKind SlipKind(int soapStyle)
        {
            if (Cosmetics.IsDarkMage(CosmeticSlot.Soap, soapStyle)) return StunKind.Cursed;
            if (Cosmetics.IsSpartan(CosmeticSlot.Soap, soapStyle)) return StunKind.Surfed;
            return StunKind.Slipped;
        }

        /// <summary>A lightning strike just next to us: 20% slower for a second. Several add up (-20% each, each
        /// for its own second). A SHIELD doesn't keep it off - and isn't used up by it.</summary>
        public void Jolt(int lightningStyle = 0)
        {
            if (!CanBeHit) return;
            if (hardStun != StunKind.Zapped) ShockStyle = lightningStyle;
            jolts.Add(Time.time + BoxEffects.StunSeconds);
            Sound(Sfx.FxCrack);
            if (Stunned != null) Stunned(StunKind.Jolted);
        }

        void StartStun(StunKind kind, float seconds = BoxEffects.StunSeconds)
        {
            hardStun = kind;
            stunUntil = Time.time + seconds;
            lastJumpPressedTime = -10f;
            Sound(kind == StunKind.Zapped ? Sfx.FxCrack : (kind == StunKind.Cursed ? (AudioManager.Has(Sfx.DmCroak) ? Sfx.DmCroak : Sfx.DmPages) : (kind == StunKind.Surfed ? Sfx.SpClang : Sfx.FxThaw)));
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
            bool spartanWall = Cosmetics.IsSpartan(CosmeticSlot.Shield, ShieldStyle);
            if (spartanWall)
            {
                // the outermost aspis cracks along a lambda and bursts into gold shards with a flash
                Vector3 at = transform.position + (Vector3)PhalanxSpot(ShieldLayers);
                Particles.GoldShards(at);
                var crack = NeonDraw.Line(null, "LambdaCrack", NeonDraw.Hdr(Cosmetics.HotGold, 4f), 0.07f, false,
                    new[] { at + new Vector3(-0.3f, -0.3f), at + new Vector3(0f, 0.35f), at + new Vector3(0.3f, -0.3f) }, 30);
                Destroy(crack.gameObject, 0.15f);
            }
            if (Cosmetics.IsDarkMage(CosmeticSlot.Shield, ShieldStyle))   // the outer orbit of the whirl blows apart
                Particles.Burst(transform.position + Vector3.up * 0.1f, Cosmetics.DarkLight, 30, 7f, 0.4f, 0.6f, Particles.Tex.Flame, -0.3f);
            if (isLocalPlayer) AudioManager.Play(Cosmetics.IsDarkMage(CosmeticSlot.Shield, ShieldStyle) ? Sfx.DmShield : (spartanWall ? Sfx.SpShieldBreak : Sfx.FxShield), 0.8f, spartanWall ? 1f : 0.7f);
            UpdateShieldVisual();
        }

        void MakeIce()
        {
            ClearIce();
            int style = Outfit != null ? Outfit.look[CosmeticSlot.Freeze] : 0;
            ice = EffectSkins.MakeFreeze(transform, style, 1f, 15, 23);
            if (visual != null) visual.Frozen = EffectSkins.PoseFor(style);
        }

        void ClearIce()
        {
            frozen = false; cracked = false;
            if (ice != null) { Destroy(ice.gameObject); ice = null; }
            if (visual != null) visual.Frozen = StickmanVisual.FrozenPose.None;
        }

        /// <summary>Second life: instead of dying, come back a bit behind on safe ground.</summary>
        bool Revive()
        {
            if (level == null) return false;
            float x = transform.position.x;
            // come back about a second before the obstacle that got us (so it can be done again);
            // fallback: safe ground ~10 m behind
            Vector3 spot = Vector3.zero;
            bool found = level.IsCastle && level.CastleRespawnSpot(x, LastFloorTop, out spot);
            if (!found) found = level.RespawnSpotFor(x, out spot);
            for (float back = BoxEffects.SecondLifeBack; back <= BoxEffects.SecondLifeBack + 12f && !found; back += 1.5f)
                found = level.FindSafeSpot(x - back, 1.5f, out spot) && spot.x < x - 3f;
            if (!found && !level.FindSafeSpot(x - BoxEffects.SecondLifeBack, BoxEffects.SecondLifeBack + 8f, out spot)) return false;
            // everything from there on works for us again (doors shut, platforms whole, orbs unused)
            foreach (var sw in TrackSwitch.All) if (sw != null && sw.transform.position.x > spot.x - 0.5f) sw.ResetFor(this);
            foreach (var orb in level.GetComponentsInChildren<JumpOrb>()) if (orb.transform.position.x > spot.x) orb.ResetFor(this);
            ResetCastleFor(spot.x);
            shieldedFrom.Clear();
            Effect = BoxEffect.None;
            Explosion.Spawn(transform.position, BoxEffects.ColorOf(BoxEffect.SecondLife), 1.8f, 0.4f);
            PlaceAt(spot);
            reviveGraceUntil = Time.time + 1f;
            Explosion.Spawn(spot, BoxEffects.ColorOf(BoxEffect.SecondLife), 2.4f, 0.6f);
            Sound(Sfx.FxRevive);
            Revives++;
            JumpLifeFx.SecondLife(spot, Outfit != null ? Outfit.look[CosmeticSlot.SecondLife] : 0);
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
            EndHang();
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
            PlaceAt(spot);
            TeleportFx.Play(from, spot, Outfit != null ? Outfit.look[CosmeticSlot.Teleport] : 0);
            return true;
        }

        /// <summary>The shield shape this runner wears (its outfit's SHIELD style).</summary>
        int ShieldStyle { get { return Outfit != null ? Outfit.look[CosmeticSlot.Shield] : 0; } }

        void UpdateShieldVisual()
        {
            ShowShieldRings(transform, shieldRings, ShieldLayers, ShieldStyle);
        }

        /// <summary>SPARTAN phalanx: where each shield layer's aspis is held - 1 in front, 2 overhead, 3 behind.</summary>
        public static Vector2 PhalanxSpot(int layer)
        {
            return layer == 0 ? new Vector2(0.75f, 0.15f) : (layer == 1 ? new Vector2(0.15f, 1.3f) : new Vector2(-0.7f, 0.15f));
        }

        /// <summary>The red disc and gold lambda of a SPARTAN shield-wall aspis (the line itself is its gold rim).</summary>
        static void ShowAspis(LineRenderer rim, bool on, int layer)
        {
            var face = rim.transform.Find("Aspis");
            if (on && face == null)
            {
                face = new GameObject("Aspis").transform;
                face.SetParent(rim.transform, false);
                Vector2 c = PhalanxSpot(layer);
                NeonDraw.Line(face, "Disc", NeonDraw.Hdr(Cosmetics.SpartaRed, 1.6f), 0.46f, true, NeonDraw.CirclePoints(c, 0.24f, 16), 21);
                NeonDraw.Line(face, "Lambda", NeonDraw.Hdr(Cosmetics.SpartaGold, 2.4f), 0.06f, false,
                    new[] { new Vector3(c.x - 0.2f, c.y - 0.2f), new Vector3(c.x, c.y + 0.24f), new Vector3(c.x + 0.2f, c.y - 0.2f) }, 23);
            }
            if (face != null && face.gameObject.activeSelf != on) face.gameObject.SetActive(on);
        }

        /// <summary>A DARK MAGE shield layer: flames orbiting round the body's vertical axis (seen from the side
        /// they sway left and right) and rising, so together they read as a whirlwind.</summary>
        static ParticleSystem DarkWhirl(Transform parent, int layer)
        {
            var ps = DarkWhirlLayer(parent, layer, 21, 1f, Color.clear);
            ps.gameObject.name = "DarkWhirl";
            // the outline: the same flames (same seed), a little bigger and light, just behind them
            var rim = DarkWhirlLayer(ps.transform, layer, 20, 1.3f, new Color(0.85f, 0.95f, 1f, 0.75f));
            rim.transform.localPosition = Vector3.zero;
            rim.gameObject.name = "Outline";
            return ps;
        }

        static ParticleSystem DarkWhirlLayer(Transform parent, int layer, int order, float scale, Color tint)
        {
            var ps = Particles.Create(parent, new Vector3(0f, -0.85f, 0f), Particles.Tex.Flame, order, true);
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.useAutoRandomSeed = false;
            ps.randomSeed = (uint)(1234 + layer * 77);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;   // the whirl runs with the runner
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.38f * scale, 0.62f * scale);
            main.startColor = tint.a > 0f ? new ParticleSystem.MinMaxGradient(tint)
                : new ParticleSystem.MinMaxGradient(Cosmetics.DarkLight, new Color(0.65f, 0.55f, 1f));   // bright enough to read on the dark track
            var em = ps.emission;
            em.rateOverTime = (40f + 15f * layer) * Particles.Density;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.6f + 0.28f * layer;
            shape.radiusThickness = 0f;
            shape.rotation = new Vector3(90f, 0f, 0f);   // the circle lies flat round the runner
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.y = new ParticleSystem.MinMaxCurve(1.4f, 2f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(layer % 2 == 0 ? 7f : -6f);
            var col = ps.colorOverLifetime;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.15f), new GradientAlphaKey(0.6f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));
            ps.Play();
            return ps;
        }

        /// <summary>One bubble per shield around the stickman, each a little wider and fainter than the one
        /// inside it, in the wearer's SHIELD style (shared with the ghosts and the customize preview).
        /// Call every frame while shown: some styles move.</summary>
        public static void ShowShieldRings(Transform parent, LineRenderer[] rings, int layers, int style)
        {
            Color c = Cosmetics.ColorOf(CosmeticSlot.Shield, style);
            for (int i = 0; i < rings.Length; i++)
            {
                bool on = i < layers;
                if (on && rings[i] == null)
                    rings[i] = NeonDraw.Line(parent, "ShieldBubble" + (i + 1), NeonDraw.Hdr(c, 1.8f, 0.8f - 0.15f * i), 0.06f - 0.01f * i, true, new Vector3[2], 22);
                var lr = rings[i];
                if (lr == null) continue;
                if (lr.gameObject.activeSelf != on) lr.gameObject.SetActive(on);
                if (!on) continue;
                lr.sharedMaterial = NeonDraw.GetMaterial(NeonDraw.Hdr(c, 1.8f, 0.8f - 0.15f * i));
                bool spartan = Cosmetics.IsSpartan(CosmeticSlot.Shield, style);
                ShowAspis(lr, spartan, i);
                bool loop;
                var pts = spartan
                    // SPARTAN: a growing phalanx - one aspis per layer: in front, then overhead, then behind
                    ? OutfitShapes.ShieldShape(0, PhalanxSpot(i), 0.48f, Time.time, out loop)
                    : OutfitShapes.ShieldShape(style, new Vector2(0f, 0.1f), 1.25f + 0.22f * i, Time.time, out loop);
                lr.loop = loop;
                if (lr.positionCount != pts.Length) lr.positionCount = pts.Length;
                lr.SetPositions(pts);
                // DARK MAGE: no ring - a whirlwind of dark flames turning round the body and rising as they turn,
                // one more orbit (wider) per shield layer
                bool dark = Cosmetics.IsDarkMage(CosmeticSlot.Shield, style);
                if (lr.enabled == dark) lr.enabled = !dark;
                var fire = lr.transform.Find("DarkWhirl");
                if (dark && fire == null) fire = DarkWhirl(lr.transform, i).transform;
                if (fire != null && fire.gameObject.activeSelf != dark) fire.gameObject.SetActive(dark);
            }
        }
    }
}
