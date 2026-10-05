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
        public int EffectJumpsLeft { get; private set; }
        public float EffectSecondsLeft { get { return Mathf.Max(0f, effectUntil - Time.time); } }
        /// <summary>Extra points from boxes this run (they add up and are never taken away).</summary>
        public int BonusPoints { get; private set; }
        /// <summary>Boxes opened this run, and what the last one was worth.</summary>
        public int BoxesTaken { get; private set; }
        public int LastBoxPoints { get; private set; }
        /// <summary>Fired when this runner opens a box (with what it got).</summary>
        public event System.Action<BoxEffect> BoxTaken;
        float effectUntil;
        float appliedTimeK = 1f;
        bool airJumpUsed;
        float shieldGraceUntil = -10f;
        readonly HashSet<Collider2D> shieldedFrom = new HashSet<Collider2D>();
        LineRenderer shieldBubble;
        int windCount;
        readonly System.Collections.Generic.HashSet<int> triggered = new System.Collections.Generic.HashSet<int>();

        /// <summary>Buttons / platforms this runner triggered in the current run.</summary>
        public bool HasTriggered(int switchId) { return triggered.Contains(switchId); }
        public void MarkTriggered(int switchId) { triggered.Add(switchId); }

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
            EffectJumpsLeft = 0;
            BonusPoints = 0;
            BoxesTaken = 0;
            LastBoxPoints = 0;
            appliedTimeK = 1f;
            effectUntil = 0f;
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
            if (IsTimed(Effect) && Time.time >= effectUntil) { Effect = BoxEffect.None; }

            // landing sound after a real jump / fall
            if (IsRunning && IsGrounded && !wasGrounded && Time.time - airborneSince > 0.2f) Sound(Sfx.Land);
            if (!IsGrounded && wasGrounded) airborneSince = Time.time;
            wasGrounded = IsGrounded;

            Vector2 v = rb.linearVelocity;
            // SPEED x2 / SLOW MOTION play YOUR runner faster/slower in time: the same jump draws the same
            // arc in space (vertical speed x k, gravity x k^2), so every obstacle stays passable - only
            // the reaction time changes.
            float k = EffectSpeedFactor();
            if (!Mathf.Approximately(k, appliedTimeK)) { v.y *= k / appliedTimeK; appliedTimeK = k; }
            float baseSpeed = (IsRunning && level != null) ? level.SpeedAt(Distance) : 0f;
            CurrentSpeed = baseSpeed * BoostFactor() * k;
            v.x = CurrentSpeed;

            bool buffered = Time.time - lastJumpPressedTime <= jumpBufferTime;
            bool canJump = Time.time - lastGroundedTime <= coyoteTime;
            if (IsRunning && buffered && canJump)
            {
                float jv = jumpVelocity;
                if ((Effect == BoxEffect.HighJumps || Effect == BoxEffect.LowJumps) && EffectJumpsLeft > 0)
                {
                    jv *= Effect == BoxEffect.HighJumps ? HighJumpFactor : LowJumpFactor;   // twice / half as high
                    if (--EffectJumpsLeft <= 0) Effect = BoxEffect.None;
                }
                v.y = jv * dir * k;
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
                v.y = currentOrb.jumpVelocity * dir * k;
                canCutJump = false;
                highJumpPlayed = true;
                lastJumpPressedTime = -10f;
                airborneSince = Time.time;
                Sound(Sfx.JumpHigh, 0.9f, 1.25f);
            }
            else if (IsRunning && buffered && Effect == BoxEffect.DoubleJump && !IsGrounded && !airJumpUsed)
            {
                // double jump (box): one extra jump in the air
                v.y = jumpVelocity * dir * k;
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
            if (windCount > 0 && !IsGrounded && dir > 0f && v.y < windRiseSpeed * k)
                v.y = Mathf.MoveTowards(v.y, windRiseSpeed * k, 90f * k * k * Time.fixedDeltaTime);

            // still holding a little after take-off = high jump: add the "boost" sweep
            if (!highJumpPlayed && canCutJump && jumpHeld && Time.time - takeoffTime > 0.14f)
            {
                highJumpPlayed = true;
                Sound(Sfx.JumpHigh, 0.8f);
            }
            if (!jumpHeld || v.y * dir <= 0f) highJumpPlayed = true;

            float g = (v.y * dir < 0f) ? gravityScale * fallGravityMultiplier : gravityScale;
            rb.gravityScale = g * dir * k * k;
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
            if (hzc != null && hzc.IsArmedFor(this)) { if (ShieldBlocks(c.collider)) return; Die("hazard"); return; }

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
            if (hz != null && hz.IsArmedFor(this)) { if (ShieldBlocks(other)) return; Die("hazard"); return; }
            if (!IsRunning) return;

            var box = other.GetComponentInParent<MysteryBox>();
            if (box != null)
            {
                if (box.TryTake(this)) OpenBox(BoxEffects.All[UnityEngine.Random.Range(0, BoxEffects.All.Length)]);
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

        public const float HighJumpFactor = 1.4142f;   // jump speed x sqrt(2) = twice as high
        public const float LowJumpFactor = 0.7071f;    // half as high

        static bool IsTimed(BoxEffect e)
        {
            return e == BoxEffect.Fast || e == BoxEffect.Slow || e == BoxEffect.DoubleJump || e == BoxEffect.Fog;
        }

        float EffectSpeedFactor()
        {
            if (Effect == BoxEffect.Fast) return 2f;
            if (Effect == BoxEffect.Slow) return 0.5f;
            return 1f;
        }

        /// <summary>
        /// A box was opened: points first (+1, +2, ... up to +5 for each next box this run, doubled by
        /// DOUBLE POINTS), then its effect, which replaces the previous one.
        /// </summary>
        public void OpenBox(BoxEffect e)
        {
            BoxesTaken++;
            int pts = BoxEffects.PointsFor(BoxesTaken);
            if (e == BoxEffect.DoublePoints) pts *= 2;
            BonusPoints += pts;
            LastBoxPoints = pts;
            if (isLocalPlayer && e != BoxEffect.DoublePoints) AudioManager.Play(Sfx.FxPoint, 0.5f);   // the coin, under the effect sound
            ApplyEffect(e);
        }

        /// <summary>Just the effect (no points); the new effect replaces the old one.</summary>
        public void ApplyEffect(BoxEffect e)
        {
            Effect = BoxEffect.None;
            EffectJumpsLeft = 0;
            effectUntil = 0f;
            switch (e)
            {
                case BoxEffect.DoublePoints: break;   // its points were doubled in OpenBox
                case BoxEffect.Fast: Effect = e; effectUntil = Time.time + BoxEffects.FastSeconds; break;
                case BoxEffect.Slow: Effect = e; effectUntil = Time.time + BoxEffects.SlowSeconds; break;
                case BoxEffect.HighJumps:
                case BoxEffect.LowJumps: Effect = e; EffectJumpsLeft = BoxEffects.JumpCount; break;
                case BoxEffect.Shield: Effect = e; break;
                case BoxEffect.DoubleJump: Effect = e; effectUntil = Time.time + BoxEffects.DoubleJumpSeconds; airJumpUsed = false; break;
                case BoxEffect.Fog: Effect = e; effectUntil = Time.time + BoxEffects.FogSeconds; break;
                case BoxEffect.Teleport:
                    if (!Teleport(BoxEffects.TeleportMeters))
                    {
                        // nowhere safe to land right now: the box gives something else instead
                        ApplyEffect(BoxEffects.All[UnityEngine.Random.Range(1, BoxEffects.All.Length - 1)]);   // not DOUBLE POINTS / TELEPORT
                        return;
                    }
                    break;
            }
            if (isLocalPlayer) AudioManager.Play(BoxEffects.SoundOf(e));
            UpdateShieldVisual();
            if (BoxTaken != null) BoxTaken(e);
        }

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
            SetGravity(1f, false);
            transform.position = spot;
            rb.position = spot;
            rb.linearVelocity = new Vector2(CurrentSpeed, 0f);
            currentOrb = null;
            windCount = 0;
            canCutJump = false;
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
            float k = EffectSpeedFactor();
            if (v.y * GravityDir >= pad.launchVelocity * k * 0.9f) return;
            v.y = pad.launchVelocity * GravityDir * k;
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
