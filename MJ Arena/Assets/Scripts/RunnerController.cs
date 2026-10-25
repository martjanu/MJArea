using System.Collections.Generic;
using System;
using UnityEngine;

namespace MJArena
{
    /// <summary>Where a runner gets its button presses from (the player's finger, or a bot).</summary>
    public interface IRunnerInput
    {
        bool PressedThisFrame();
        bool IsHeld();
    }

    /// <summary>
    /// Auto-running stickman. Tap = jump, hold longer = jump higher.
    /// Dies on hazards, on hitting a wall from the side, or on falling out of the level.
    /// Also reacts to track gadgets: jump pads, jump orbs, speed pads, wind, gravity gates, buttons.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class RunnerController : MonoBehaviour
    {
        [Header("Jump")]
        [Tooltip("Upward speed at the start of a jump. Higher = higher and longer jumps.")]
        public float jumpVelocity = 13f;
        public float gravityScale = 3.5f;
        [Tooltip("Extra gravity while falling, for a snappier jump.")]
        public float fallGravityMultiplier = 1.4f;
        [Tooltip("When the finger is released early, upward speed is multiplied by this (short hop).")]
        [Range(0.1f, 1f)] public float jumpCutMultiplier = 0.45f;
        [Tooltip("A jump still works this long after running off an edge.")]
        public float coyoteTime = 0.1f;
        [Tooltip("A tap this long before landing still triggers a jump on landing.")]
        public float jumpBufferTime = 0.12f;

        [Header("Gadgets")]
        public float speedBoostMultiplier = 1.6f;
        public float speedBoostSeconds = 1.2f;
        public float windRiseSpeed = 10f;

        [Header("Owner")]
        [Tooltip("False for bots: no sounds for their jumps, quieter crash, they don't press your buttons.")]
        public bool isLocalPlayer = true;
        /// <summary>Null = the player's own input (touch / mouse / keyboard).</summary>
        public IRunnerInput input;

        [Header("References")]
        public LevelGenerator level;
        public StickmanVisual visual;

        public bool IsRunning { get; private set; }
        /// <summary>Crossed the finish line (3 km). Can't die any more; stops a little further and dances.</summary>
        public bool Finished { get; private set; }
        /// <summary>Fired once when this runner crosses the finish line.</summary>
        public event System.Action Crossed;
        const float RunOutAfterFinish = 10f;
        public bool IsDead { get; private set; }
        public bool IsGrounded { get; private set; }
        public float CurrentSpeed { get; private set; }
        public float Distance { get { return transform.position.x - startX; } }
        /// <summary>1 = normal, -1 = upside down (running on the ceiling).</summary>
        public float GravityDir { get; private set; } = 1f;
        public bool Boosted { get { return Time.time < boostUntil + 0.3f; } }
        /// <summary>A press right now would start a jump (on the ground or within coyote time).</summary>
        public bool CanJumpNow { get { return IsGrounded || Time.time - lastGroundedTime <= coyoteTime; } }

        public event Action<string> Died;

        Rigidbody2D rb;
        public Collider2D Collider { get; private set; }
        float startX;
        float lastGroundedTime = -10f;
        float lastJumpPressedTime = -10f;
        bool jumpHeld;
        bool groundedThisStep;
        bool canCutJump;
        int startFrame = -1;
        float takeoffTime = -10f, airborneSince = -10f;
        bool highJumpPlayed = true, wasGrounded;
        float boostUntil = -10f;
        JumpOrb currentOrb;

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
        int windCount;
        readonly System.Collections.Generic.HashSet<int> triggered = new System.Collections.Generic.HashSet<int>();

        /// <summary>Buttons / platforms this runner triggered in the current run.</summary>
        public bool HasTriggered(int switchId) { return triggered.Contains(switchId); }
        public void MarkTriggered(int switchId) { triggered.Add(switchId); }
        public void UnmarkTriggered(int switchId) { triggered.Remove(switchId); }

        /// <summary>Stops running and stands still (end of a run for the survivor).</summary>
        /// <summary>Stops on the spot and stays there (won the run): no more running, falling or crashing.</summary>
        public void Freeze()
        {
            IsRunning = false;
            CurrentSpeed = 0f;
            if (rb == null) return;
            rb.linearVelocity = Vector2.zero;
            rb.simulated = false;
        }

        public void Halt()
        {
            IsRunning = false;
            CurrentSpeed = 0f;
            if (rb != null) rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        }

        void Sound(Sfx s, float volume = 1f, float pitch = 0f)
        {
            if (isLocalPlayer) AudioManager.Play(s, volume, pitch);
        }

        void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            rb.gravityScale = gravityScale;
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            var col = GetComponent<Collider2D>();
            Collider = col;
            if (col != null) col.sharedMaterial = new PhysicsMaterial2D("RunnerNoFriction") { friction = 0f, bounciness = 0f };

            startX = transform.position.x;
            if (visual == null) visual = GetComponentInChildren<StickmanVisual>();
        }

        public void StartRunning()
        {
            if (IsDead) return;
            IsRunning = true;
            startFrame = Time.frameCount;
            RunClock.Restart();
        }

        /// <summary>Puts the runner back at the start, alive and standing (used between runs).</summary>
        public void ResetAt(Vector3 position)
        {
            IsDead = false;
            IsRunning = false;
            Finished = false;
            if (visual != null) visual.Dancing = false;
            IsGrounded = false;
            CurrentSpeed = 0f;
            groundedThisStep = false;
            canCutJump = false;
            lastGroundedTime = -10f;
            lastJumpPressedTime = -10f;
            transform.position = position;
            rb.position = position;
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.simulated = true;
            jumpHeld = false;
            startX = position.x;
            wasGrounded = false;
            airborneSince = Time.time;
            highJumpPlayed = true;
            boostUntil = -10f;
            currentOrb = null;
            windCount = 0;
            triggered.Clear();
            Effect = BoxEffect.None;
            BoxesTaken = 0;
            effectUntil = 0f;
            reviveGraceUntil = -10f;
            ClearIce();
            airJumpUsed = false;
            shieldGraceUntil = -10f;
            shieldedFrom.Clear();
            UpdateShieldVisual();
            SetGravity(1f, false);
            if (visual != null)
            {
                visual.gameObject.SetActive(true);
                visual.ResetVisual();
            }
        }

        /// <summary>Hides the runner completely (spectator who joined mid-match).</summary>
        public bool IsHidden { get; private set; }

        public void SetHidden(bool hidden)
        {
            IsHidden = hidden;
            if (visual != null) visual.gameObject.SetActive(!hidden);
            rb.simulated = !hidden && !IsDead;
        }

        void Update()
        {
            UpdateBadge();
            if (IsDead) return;

            if (input == null)   // the player; bots are read in FixedUpdate (frame-rate independent)
            {
                bool pressed = GameInput.PressedThisFrame();
                jumpHeld = GameInput.IsHeld();
                if (IsRunning && Time.frameCount != startFrame && pressed)
                    lastJumpPressedTime = Time.time;
            }

            if (visual != null) visual.SetState(IsGrounded, CurrentSpeed, IsRunning);

            if (level != null && (transform.position.y < level.KillY || transform.position.y > level.KillTopY)) Die("fell");

            // the finish line: cross it, run out a few metres, stop and celebrate
            if (IsRunning && level != null && !Finished && Distance >= LevelGenerator.FinishDistance)
            {
                Finished = true;
                Effect = BoxEffect.None; UpdateShieldVisual(); ClearIce();
                Explosion.Spawn(transform.position, new Color(1f, 0.82f, 0.24f), 2.6f, 0.5f);
                AudioManager.Play(Sfx.Finish, isLocalPlayer ? 1f : 0.5f);   // everyone hears a finish, yours loudest
                if (Crossed != null) Crossed();
            }
            if (Finished && IsRunning && Distance >= LevelGenerator.FinishDistance + RunOutAfterFinish && IsGrounded)
            {
                Freeze();
                if (visual != null) visual.Dancing = true;
            }
        }

        void FixedUpdate()
        {
            if (IsDead) return;
            float dir = GravityDir;

            if (input != null)
            {
                if (input is BotBrain) ((BotBrain)input).Think();
                bool pressed = input.PressedThisFrame();
                jumpHeld = input.IsHeld();
                if (IsRunning && pressed) lastJumpPressedTime = Time.time;
            }

            IsGrounded = groundedThisStep;
            groundedThisStep = false;
            if (IsGrounded) { lastGroundedTime = Time.time; airJumpUsed = false; }
            if (IsTimed(Effect) && Time.time >= effectUntil && !(Effect == BoxEffect.Freeze && !frozen)) { Effect = BoxEffect.None; UpdateShieldVisual(); }
            UpdateFreeze();

            // landing sound after a real jump / fall
            if (IsRunning && IsGrounded && !wasGrounded && Time.time - airborneSince > 0.2f) Sound(Sfx.Land);
            if (!IsGrounded && wasGrounded) airborneSince = Time.time;
            wasGrounded = IsGrounded;

            Vector2 v = rb.linearVelocity;
            float baseSpeed = (IsRunning && level != null) ? level.SpeedAt(Distance) : 0f;
            CurrentSpeed = frozen ? 0f : baseSpeed * BoostFactor() * (Effect == BoxEffect.SpeedBoost ? BoxEffects.SpeedBoostFactor : 1f);
            v.x = CurrentSpeed;
            if (frozen) { lastJumpPressedTime = -10f; rb.WakeUp(); }   // no jumping out of the ice; stay in contact with the ground


            bool buffered = Time.time - lastJumpPressedTime <= jumpBufferTime;
            bool canJump = Time.time - lastGroundedTime <= coyoteTime;
            if (IsRunning && buffered && canJump)
            {
                v.y = jumpVelocity * dir;
                canCutJump = true;
                takeoffTime = Time.time;
                airborneSince = Time.time;
                highJumpPlayed = false;
                Sound(Sfx.Jump);
                lastJumpPressedTime = -10f;
                lastGroundedTime = -10f;
            }
            else if (IsRunning && buffered && currentOrb != null && !IsGrounded && currentOrb.explosive && currentOrb.TryUse(this))
            {
                // pink orb: it's a bomb
                Explosion.Spawn(currentOrb.transform.position, new Color(1f, 0.24f, 0.66f), 3f, 0.55f);
                if (isLocalPlayer) AudioManager.Play(Sfx.Explosion);
                Die("explosion");
                return;
            }
            else if (IsRunning && buffered && currentOrb != null && !IsGrounded && currentOrb.TryUse(this))
            {
                // jump orb: a fresh full jump in mid-air
                v.y = currentOrb.jumpVelocity * dir;
                canCutJump = false;
                highJumpPlayed = true;
                lastJumpPressedTime = -10f;
                airborneSince = Time.time;
                Sound(Sfx.JumpHigh, 0.9f, 1.25f);
            }
            else if (IsRunning && buffered && Effect == BoxEffect.DoubleJump && !IsGrounded && !airJumpUsed)
            {
                // double jump (box): one extra jump in the air
                v.y = jumpVelocity * dir;
                canCutJump = true;
                airJumpUsed = true;
                takeoffTime = Time.time;
                highJumpPlayed = true;
                lastJumpPressedTime = -10f;
                Sound(Sfx.Jump, 0.9f, 1.3f);
            }
            else if (canCutJump && !jumpHeld && v.y * dir > 0f)
            {
                v.y *= jumpCutMultiplier;
                canCutJump = false;
            }
            if (v.y * dir <= 0f) canCutJump = false;

            // wind lifts you only while you are in the air
            if (windCount > 0 && !IsGrounded && dir > 0f && v.y < windRiseSpeed)
                v.y = Mathf.MoveTowards(v.y, windRiseSpeed, 90f * Time.fixedDeltaTime);

            // still holding a little after take-off = high jump: add the "boost" sweep
            if (!highJumpPlayed && canCutJump && jumpHeld && Time.time - takeoffTime > 0.14f)
            {
                highJumpPlayed = true;
                Sound(Sfx.JumpHigh, 0.8f);
            }
            if (!jumpHeld || v.y * dir <= 0f) highJumpPlayed = true;

            float g = (v.y * dir < 0f) ? gravityScale * fallGravityMultiplier : gravityScale;
            rb.gravityScale = g * dir;
            rb.linearVelocity = v;
        }

        float BoostFactor()
        {
            if (Time.time < boostUntil) return speedBoostMultiplier;
            float t = (Time.time - boostUntil) / 0.3f;   // ease back to normal speed
            return t >= 1f ? 1f : Mathf.Lerp(speedBoostMultiplier, 1f, t);
        }

        void OnCollisionEnter2D(Collision2D c) { HandleCollision(c); }
        void OnCollisionStay2D(Collision2D c) { HandleCollision(c); }

        void HandleCollision(Collision2D c)
        {
            if (IsDead) return;
            var hzc = c.collider.GetComponentInParent<Hazard>();
            if (hzc != null && hzc.IsArmedFor(this)) { if (ShieldBlocks(c.collider) || Time.time < reviveGraceUntil) return; Die("hazard"); return; }

            for (int i = 0; i < c.contactCount; i++)
            {
                Vector2 n = c.GetContact(i).normal;
                if (n.y * GravityDir > 0.5f) groundedThisStep = true;
                else if (IsRunning && n.x < -0.7f)
                {
                    if (c.collider.name == "Door" && ShieldBlocks(c.collider)) return;   // shield breaks through a closed door
                    Die("wall"); return;
                }
            }
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (IsDead) return;
            var hz = other.GetComponentInParent<Hazard>();
            if (hz != null && hz.IsArmedFor(this)) { if (ShieldBlocks(other) || Time.time < reviveGraceUntil) return; Die("hazard"); return; }
            if (!IsRunning) return;

            var box = other.GetComponentInParent<MysteryBox>();
            if (box != null)
            {
                if (box.TryTake(this))
                {
                    var e = BoxEffects.All[UnityEngine.Random.Range(0, BoxEffects.All.Length)];
                    if (e == BoxEffect.Teleport && Distance >= LevelGenerator.NoTeleportFrom) e = BoxEffects.RandomExcept(BoxEffect.Teleport);   // no skipping the finish
                    OpenBox(e);
                }
                return;
            }

            var pad = other.GetComponentInParent<JumpPad>();
            if (pad != null) { Launch(pad); return; }

            var orb = other.GetComponentInParent<JumpOrb>();
            if (orb != null) { currentOrb = orb; return; }

            if (other.GetComponentInParent<SpeedPad>() != null)
            {
                if (!Boosted) Sound(Sfx.Go, 0.5f, 1.4f);
                boostUntil = Time.time + speedBoostSeconds;
                return;
            }

            if (other.GetComponentInParent<WindZone2D>() != null) { windCount++; return; }

            var gate = other.GetComponentInParent<GravityGate>();
            if (gate != null) { SetGravity(gate.flipToCeiling ? -1f : 1f, true); return; }

            var sw = other.GetComponentInParent<TrackSwitch>();
            if (sw != null && sw.triggeredByTouch) sw.TriggerBy(this);
        }

        void OnTriggerExit2D(Collider2D other)
        {
            var orb = other.GetComponentInParent<JumpOrb>();
            if (orb != null && orb == currentOrb) currentOrb = null;
            if (other.GetComponentInParent<WindZone2D>() != null) windCount = Mathf.Max(0, windCount - 1);
        }

        // ---------- mystery box effects ----------

        static bool IsTimed(BoxEffect e) { return e != BoxEffect.None && e != BoxEffect.Teleport; }

        /// <summary>How much of the current effect is left: 1 = just taken, 0 = over.</summary>
        public float EffectFraction { get { return Effect == BoxEffect.None ? 0f : Mathf.Clamp01(EffectSecondsLeft / (Effect == BoxEffect.Freeze ? BoxEffects.FreezeSeconds : BoxEffects.EffectSeconds)); } }

        /// <summary>A box was opened: its effect replaces the previous one. Boxes give no points.</summary>
        public void OpenBox(BoxEffect e)
        {
            BoxesTaken++;
            ApplyEffect(e);
        }

        /// <summary>Gives this runner an effect; the new effect replaces the old one.</summary>
        public void ApplyEffect(BoxEffect e)
        {
            Effect = BoxEffect.None;
            effectUntil = 0f;
            switch (e)
            {
                case BoxEffect.Shield:
                case BoxEffect.SecondLife:
                case BoxEffect.Fog: Effect = e; effectUntil = Time.time + BoxEffects.EffectSeconds; break;   // 30 s (or until used)
                case BoxEffect.DoubleJump: Effect = e; effectUntil = Time.time + BoxEffects.EffectSeconds; airJumpUsed = false; break;
                case BoxEffect.SpeedBoost: Effect = e; effectUntil = Time.time + BoxEffects.EffectSeconds; break;
                case BoxEffect.Freeze: Effect = e; effectUntil = Time.time + BoxEffects.FreezeSeconds; break;   // starts counting when you land
                case BoxEffect.Teleport:
                    if (!Teleport(BoxEffects.TeleportMeters))
                    {
                        // nowhere safe to land right now: the box gives something else instead
                        ApplyEffect(BoxEffects.RandomExcept(BoxEffect.Teleport));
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
                if (!IsGrounded || !IsRunning) { effectUntil = Time.time + BoxEffects.FreezeSeconds; return; }   // waiting to land
                MakeIce();
                frozen = true; cracked = false;
                frozenUntil = Time.time + BoxEffects.FreezeSeconds;
                effectUntil = frozenUntil;
                Sound(Sfx.FxFreeze);
                return;
            }
            float left = frozenUntil - Time.time;
            if (!cracked && left <= BoxEffects.FreezeSeconds - BoxEffects.FreezeCrackAt)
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
            if (left <= 0f)
            {
                Effect = BoxEffect.None;
                Explosion.Spawn(transform.position, BoxEffects.ColorOf(BoxEffect.Freeze), 2.2f, 0.45f);
                IceShards.Spawn(transform.position, level);   // the block bursts into shards that stay on the ground
                Sound(Sfx.FxThaw);
                ClearIce();
            }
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

        /// <summary>Puts the runner on a spot mid-run (teleport, second life), upright and running.</summary>
        void PlaceAt(Vector3 spot)
        {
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
            if (badge != null) badge.Show(on ? Effect : BoxEffect.None, EffectFraction, GravityDir < 0f);
        }
        EffectBadge badge;

        void OnDestroy() { if (badge != null) Destroy(badge.gameObject); }


        /// <summary>Shield: survive one hit by a hazard or a closed door. Returns true if the hit is ignored.</summary>
        bool ShieldBlocks(Collider2D col)
        {
            bool grace = Time.time < shieldGraceUntil || shieldedFrom.Contains(col);
            if (!grace && Effect != BoxEffect.Shield) return false;
            if (!grace)
            {
                Effect = BoxEffect.None;
                shieldGraceUntil = Time.time + 0.5f;   // the rest of the same spike strip / saw doesn't count
                Explosion.Spawn(transform.position, new Color(0.5f, 0.9f, 1f), 1.8f, 0.4f);
                if (isLocalPlayer) AudioManager.Play(Sfx.FxShield, 0.8f, 0.7f);
                UpdateShieldVisual();
            }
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

        void SetGravity(float dir, bool playSound)
        {
            bool changed = !Mathf.Approximately(dir, GravityDir);
            GravityDir = dir;
            rb.gravityScale = gravityScale * dir;
            if (changed) canCutJump = false;
            if (visual != null)
            {
                var s = visual.transform.localScale;
                visual.transform.localScale = new Vector3(s.x, Mathf.Abs(s.y) * dir, s.z);
            }
            if (playSound && changed) Sound(Sfx.JumpHigh, 0.8f, dir < 0f ? 0.7f : 1.4f);
        }

        /// <summary>Jump pad: big jump that cannot be cut short.</summary>
        void Launch(JumpPad pad)
        {
            Vector2 v = rb.linearVelocity;
            if (v.y * GravityDir >= pad.launchVelocity * 0.9f) return;
            v.y = pad.launchVelocity * GravityDir;
            rb.linearVelocity = v;
            canCutJump = false;
            highJumpPlayed = true;
            lastJumpPressedTime = -10f;
            lastGroundedTime = -10f;
            airborneSince = Time.time;
            if (isLocalPlayer) pad.Fired();
            Sound(Sfx.JumpHigh);
        }

        public void Die(string reason)
        {
            if (IsDead) return;
            if (Finished && reason != "cap") return;   // past the finish line nothing can hurt you
            if (IsRunning && Effect == BoxEffect.SecondLife && reason != "cap" && Revive()) return;
            ClearIce();
            IsDead = true;
            IsRunning = false;
            Vector2 vel = rb.linearVelocity;
            rb.simulated = false;
            if (isLocalPlayer) AudioManager.Play(Sfx.Crash);
            else AudioManager.Play(Sfx.Crash, 0.45f, UnityEngine.Random.Range(0.85f, 0.95f));
            if (visual != null) visual.Shatter(vel);
            if (Died != null) Died(reason);
        }

        // ---- Numbers the level generator uses to keep every gap jumpable ----

        public float MaxJumpHeight
        {
            get { return jumpVelocity * jumpVelocity / (2f * Mathf.Abs(Physics2D.gravity.y) * gravityScale); }
        }

        /// <summary>Air time of a full jump that lands dropHeight lower than it started.</summary>
        public float JumpAirTime(float dropHeight)
        {
            float g = Mathf.Abs(Physics2D.gravity.y) * gravityScale;
            float gDown = g * fallGravityMultiplier;
            float tUp = jumpVelocity / g;
            float fall = Mathf.Max(0.01f, MaxJumpHeight + dropHeight);
            return tUp + Mathf.Sqrt(2f * fall / gDown);
        }
    }
}
