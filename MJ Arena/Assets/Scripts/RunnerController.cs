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
    public partial class RunnerController : MonoBehaviour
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
        /// <summary>The clothes and trail drawn on the visual (your saved outfit on your own runner).</summary>
        public StickmanOutfit Outfit { get; private set; }

        public bool IsRunning { get; private set; }
        /// <summary>Crossed the finish line (LevelGenerator.FinishDistance). Can't die any more; stops a little further and dances.</summary>
        public bool Finished { get; private set; }
        /// <summary>The exact moment (Time.time) the finish line was crossed, between two frames - not just the
        /// frame it was noticed in, so close finishes (and fast-forward) still get a clear order.</summary>
        public float CrossTime { get; private set; }
        float lastFrameDistance, lastFrameTime;
        /// <summary>Fired once when this runner crosses the finish line.</summary>
        public event System.Action Crossed;
        const float RunOutAfterFinish = 10f;
        public bool IsDead { get; private set; }
        public bool IsGrounded { get; private set; }
        public float CurrentSpeed { get; private set; }
        public float Distance { get { return transform.position.x - startX; } }
        /// <summary>Where the track starts for this runner (the start line's back, not its own place in the line).</summary>
        public float TrackStartX { get { return startX; } }
        /// <summary>1 = normal, -1 = upside down (running on the ceiling).</summary>
        public float GravityDir { get; private set; } = 1f;
        public bool Boosted { get { return Time.time < boostUntil + 0.3f; } }
        /// <summary>A press right now would start a jump (on the ground or within coyote time).</summary>
        public bool CanJumpNow { get { return !MarathonBoosting && (IsGrounded || Time.time - lastGroundedTime <= coyoteTime); } }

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

        int windCount;
        readonly System.Collections.Generic.HashSet<int> triggered = new System.Collections.Generic.HashSet<int>();

        /// <summary>Buttons / platforms this runner triggered in the current run.</summary>
        public bool HasTriggered(int switchId) { return triggered.Contains(switchId); }
        public void MarkTriggered(int switchId) { if (triggered.Add(switchId) && SwitchTriggered != null) SwitchTriggered(switchId); }
        /// <summary>Raised when this runner triggers a switch. A host bot sends it over the network with this
        /// (your own runner reports through TrackSwitch.Reported), so spectators see the bot's track.</summary>
        public event System.Action<int> SwitchTriggered;
        public void UnmarkTriggered(int switchId) { triggered.Remove(switchId); }

        /// <summary>Stops on the spot and stays there (won the run): no more running, falling or crashing.</summary>
        public void Freeze()
        {
            IsRunning = false;
            CurrentSpeed = 0f;
            if (rb == null) return;
            rb.linearVelocity = Vector2.zero;
            rb.simulated = false;
        }

        void Sound(Sfx s, float volume = 1f, float pitch = 0f)
        {
            if (isLocalPlayer) AudioManager.Play(Outfit != null ? AudioManager.SetSound(s, Outfit.look) : s, volume, pitch);
        }

        Sfx LookSound(Sfx s) { return Outfit != null ? AudioManager.SetSound(s, Outfit.look) : s; }

        static PhysicsMaterial2D noFriction;

        void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            rb.gravityScale = gravityScale;
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            var col = GetComponent<Collider2D>();
            Collider = col;
            if (col != null)
            {
                // one shared material: every runner (bots too) used to make its own and never free it
                if (noFriction == null) noFriction = new PhysicsMaterial2D("RunnerNoFriction") { friction = 0f, bounciness = 0f };
                col.sharedMaterial = noFriction;
            }

            startX = transform.position.x;
            if (visual == null) visual = GetComponentInChildren<StickmanVisual>();
            if (visual != null)
            {
                Outfit = visual.GetComponent<StickmanOutfit>();
                if (Outfit == null) Outfit = visual.gameObject.AddComponent<StickmanOutfit>();
                BoostTrail.On(visual.transform, () => MarathonBoosting);   // the marathon SPEED BOOST, seen from afar
            }
        }

        /// <summary>Forget a jump press waiting to happen (taps made while the game was paused).</summary>
        public void ClearJumpBuffer() { lastJumpPressedTime = -10f; }

        public void StartRunning()
        {
            if (IsDead) return;
            IsRunning = true;
            QueueTargetX = float.NaN;   // (off from the pursuit queue)
            startFrame = Time.frameCount;
            // only your own start sets the clock: bots set off a moment later, and restarting it
            // for them would make every moving obstacle jump mid-run
            if (isLocalPlayer) RunClock.Restart();
            if (Maps.GalaxyActive) GalaxyStarter.Fire();   // GALAXY RUN: the astronaut's flare - the signal to go
        }

        /// <summary>Puts the runner back at the start, alive and standing (used between runs).</summary>
        /// <summary>Back at the start, standing at `position`, with its distance measured from `trackStartX`
        /// (a place in the start line further ahead counts as metres already run).</summary>
        public void ResetAt(Vector3 position, float trackStartX)
        {
            ResetAt(position);
            startX = trackStartX;
        }

        public void ResetAt(Vector3 position)
        {
            IsDead = false;
            IsRunning = false;
            QueueTargetX = float.NaN;
            Finished = false;
            Lane = 0; pendingLane = -1; lastSweepX = float.NaN;
            lastFrameTime = 0f;
            LastFloorTop = float.NaN;
            groundCol = null;
            stuckFor = 0f;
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
            EndHang();
            ResetCastleFor(float.NegativeInfinity);
            CursedByBook = false;
            Effect = BoxEffect.None;
            BoxesTaken = 0;
            StraightFreezes = 0;
            SprintSoaps = 0;
            StaminaBonus = 0f;
            KeptBoosts = 0;
            BoostFired = false;
            boostArmUntil = 0f;
            LightningBoxes = 0;
            FrozeOthers = false;
            effectUntil = 0f;
            reviveGraceUntil = -10f;
            ClearIce();
            ClearStun();
            DropShield();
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

        /// <summary>MARATHON pursuit start queue: before setting off, walk right up to this x (NaN = stand still) at up to
        /// this speed. Cleared when the runner sets off or is reset.</summary>
        [System.NonSerialized] public float QueueTargetX = float.NaN;
        [System.NonSerialized] public float QueueWalkSpeed;

        public void SetHidden(bool hidden)
        {
            IsHidden = hidden;
            if (visual != null) visual.gameObject.SetActive(!hidden);
            rb.simulated = !hidden && !IsDead;
        }

        void Update()
        {
            UpdateBadge();
            if (HasShield && OutfitShapes.ShieldAnimated(ShieldStyle)) UpdateShieldVisual();   // spinning / wobbling shields
            if (IsDead) return;

            if (input == null)   // the player; bots are read in FixedUpdate (frame-rate independent)
            {
                bool pressed = GameInput.PressedThisFrame();
                jumpHeld = GameInput.IsHeld();
                if (IsRunning && Time.frameCount != startFrame && pressed)
                    lastJumpPressedTime = Time.time;
                // GALAXY RUN: up / down picks the lane (also while waiting in the pursuit queue, so you start from it)
                if (level != null && level.IsMarathon)
                {
                    int lp = GameInput.LanePressThisFrame();
                    // a tap switches to the other lane (two quick taps before the next physics step: back again)
                    if (lp == GameInput.LaneToggle) pendingLane = 1 - (pendingLane >= 0 ? pendingLane : Lane);
                    else if (lp != 0) pendingLane = lp > 0 ? 1 : 0;
                }
            }

            if (visual != null) { visual.SetState(IsGrounded, CurrentSpeed, IsRunning || CurrentSpeed > 0.05f); visual.ShockStyle = ShockStyle; visual.Stun = Stun; visual.Hanging = Hanging != null; }
            if (visual != null) visual.Board = level != null && level.IsMarathon ? (MarathonBoosting || BoostArming ? StickmanVisual.BoardPose.Prone : StickmanVisual.BoardPose.Riding) : StickmanVisual.BoardPose.None;

            if (level != null && (transform.position.y < level.KillY || transform.position.y > level.KillTopY)) Die("fell");

            // the finish line: cross it, run out a few metres, stop and celebrate
            if (IsRunning && level != null && !Finished && Distance >= level.FinishDistance)
            {
                Finished = true;
                // where between the last frame and this one we reached the line (the speed is steady over a frame)
                float moved = Distance - lastFrameDistance;
                float part = moved > 0.0001f && lastFrameTime > 0f ? Mathf.Clamp01((level.FinishDistance - lastFrameDistance) / moved) : 1f;
                CrossTime = lastFrameTime > 0f ? Mathf.Lerp(lastFrameTime, Time.time, part) : Time.time;
                Effect = BoxEffect.None; DropShield(); ClearIce();
                Explosion.Spawn(transform.position, MJArena.UI.NeonUI.Yellow, 2.6f, 0.5f);
                Particles.Finish(transform.position);   // fireworks and confetti
                AudioManager.Play(LookSound(Sfx.Finish), isLocalPlayer ? 1f : 0.5f);   // everyone hears a finish, yours loudest
                if (Crossed != null) Crossed();
            }
            lastFrameDistance = Distance;
            lastFrameTime = Time.time;
            if (Finished && IsRunning && Distance >= level.FinishDistance + RunOutAfterFinish && (IsGrounded || level.IsMarathon))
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
                if (input is BotBrain) { var bb = (BotBrain)input; bb.Think(); if (level != null && level.IsMarathon && bb.WantedLane >= 0) pendingLane = bb.WantedLane; }
                bool pressed = input.PressedThisFrame();
                jumpHeld = input.IsHeld();
                if (IsRunning && pressed) lastJumpPressedTime = Time.time;
            }

            IsGrounded = groundedThisStep;
            groundedThisStep = false;
            UpdateStun();
            if (IsGrounded) { lastGroundedTime = Time.time; airJumpUsed = false; }
            // the castle floor we last ran on (second life puts us back on it)
            if (IsGrounded && groundCol != null && (groundCol.name == "Ground" || groundCol.name == "CastleFloor")) LastFloorTop = groundCol.bounds.max.y;
            if (IsTimed(Effect) && Time.time >= effectUntil && !(Effect == BoxEffect.Freeze && !frozen)) { Effect = BoxEffect.None; UpdateShieldVisual(); }
            UpdateFreeze();

            // landing sound after a real jump / fall
            if (IsRunning && IsGrounded && !wasGrounded && Time.time - airborneSince > 0.2f) Sound(Sfx.Land);
            if (!IsGrounded && wasGrounded) airborneSince = Time.time;
            wasGrounded = IsGrounded;

            if (ChandelierStep()) return;   // swinging on a castle chandelier
            LiftStep();

            // held still while we should be running (pressed against a castle slab's side, a pocket at the end of a
            // trough...): that's a wall - a crash beats running on the spot forever
            if (IsRunning && !frozen && !IsStunned && CurrentSpeed > 1f && rb.linearVelocity.x < CurrentSpeed * 0.2f) stuckFor += Time.fixedDeltaTime;
            else stuckFor = 0f;
            if (stuckFor > 0.4f) { Die("stuck"); return; }

            Vector2 v = rb.linearVelocity;
            float baseSpeed = (IsRunning && level != null) ? level.SpeedAt(Distance) : 0f;
            CurrentSpeed = frozen || IsStunned ? 0f
                         : baseSpeed * BoostFactor() * EffectSpeedFactor() * JoltFactor + ThrowBonus();
            // GALAXY RUN bots: their run time is held to ~2:58-3:10 (BotBrain.GalaxyGovern)
            if (IsRunning && level != null && level.IsMarathon && input is BotBrain) CurrentSpeed = ((BotBrain)input).GalaxyGovern(CurrentSpeed);
            // MARATHON pursuit: waiting in the start queue, walking up towards the line (BotMatch / the room moves the target)
            if (!IsRunning && !float.IsNaN(QueueTargetX))
            {
                float gap = QueueTargetX - transform.position.x;
                CurrentSpeed = gap > 0.02f ? Mathf.Min(QueueWalkSpeed, gap / Time.fixedDeltaTime) : 0f;
            }
            v.x = CurrentSpeed;
            // MARATHON: no jumping while the fired SPEED BOOST runs (developer 2026-12-01)
            if (MarathonBoosting) lastJumpPressedTime = -10f;
            // no jumping out of the ice or while stunned; stay in contact with the ground
            if (frozen || IsStunned) { lastJumpPressedTime = -10f; rb.WakeUp(); }

            if (level != null && level.IsMarathon)
            {
                if (BoostArming && Time.time >= boostArmUntil) LaunchBoost();   // lay down a second: now it goes off
                GalaxyFlight(v);
                return;
            }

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
                // SPARTA: a jump off a rising phalanx = PHALANX PUSH (the hoplites heave you: 40 % higher)
                if (groundCol != null && groundCol.GetComponent<PhalanxBlock>() != null && PhalanxBlock.Rising)
                {
                    v.y *= PhalanxBlock.PushFactor;
                    PhalanxPushes++;
                    Sound(AudioManager.Has(Sfx.PassPush) ? Sfx.PassPush : Sfx.JumpHigh, 0.8f, 1f);
                    Particles.Burst(transform.position, SpartaLook.BronzeGlow, 10, 3f, 0.12f, 0.4f, Particles.Tex.Spark);
                }
                lastJumpPressedTime = -10f;
                lastGroundedTime = -10f;
            }
            else if (IsRunning && buffered && currentOrb != null && !IsGrounded && currentOrb.explosive && currentOrb.TryUse(this))
            {
                // pink orb: it's a bomb
                Explosion.Spawn(currentOrb.transform.position, MJArena.UI.NeonUI.Magenta, 3f, 0.55f);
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
                AirJumps++;
                JumpLifeFx.DoubleJump(transform.position + new Vector3(0f, -0.92f * dir, 0f), Outfit != null ? Outfit.look[CosmeticSlot.DoubleJump] : 0);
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

            // MARATHON: stacked STAMINA + a fired boost reach ~80 m/s, and at that speed the seam between two ground
            // pieces can catch the collider and fling the runner far above the track ("fell" at the top kill line).
            // The flat 10 km has no pads or orbs, so nothing should ever lift you faster than a jump.
            if (level != null && level.IsMarathon && v.y * dir > jumpVelocity * 1.05f)
            {
                v.y = jumpVelocity * 1.05f * dir;
                MarathonLiftClamps++;
            }

            float g = (v.y * dir < 0f) ? gravityScale * fallGravityMultiplier : gravityScale;
            rb.gravityScale = g * dir;
            rb.linearVelocity = v;
        }

        void TakeBox(MysteryBox box)
        {
            if (!box.TryTake(this)) return;
            if (isLocalPlayer && Cosmetics.IsDarkMage(CosmeticSlot.Boxes, Cosmetics.Mine[CosmeticSlot.Boxes])) AudioManager.Play(Sfx.DmBox, 0.8f);   // a spell book opens
            if (isLocalPlayer && Cosmetics.IsSpartan(CosmeticSlot.Boxes, Cosmetics.Mine[CosmeticSlot.Boxes])) AudioManager.Play(Sfx.SpBox, 0.8f);   // a shield clang
            OpenBox(RollBox());
        }

        /// <summary>Test counter: how often a marathon runner was flung up faster than a jump (seam catch).</summary>
        public static int MarathonLiftClamps;

        // ---------- GALAXY RUN (the 10 km mode): a hoverboard in two lanes (developer 2026-12-01) ----------

        /// <summary>How far above the low lane the high lane flies (boxes: LevelGenerator.LowBoxHeight / + this).</summary>
        public const float GalaxyLaneLift = 2.2f;
        /// <summary>The lane the board flies in: 0 = low, 1 = high.</summary>
        public int Lane { get; private set; }
        int pendingLane = -1;
        float lastSweepX = float.NaN;

        /// <summary>Flies the board: no jumps and no gravity - it slides to its lane's height. Up / down only while the
        /// fired boost isn't running (you lie on the board then); the queue before a pursuit start can pick a lane too.</summary>
        void GalaxyFlight(Vector2 v)
        {
            lastJumpPressedTime = -10f;
            canCutJump = false;
            if (pendingLane >= 0 && !MarathonBoosting && !BoostArming && !Finished && !frozen && !IsStunned)
            {
                if (pendingLane != Lane) Sound(Sfx.Jump, 0.6f, pendingLane == 1 ? 1.25f : 0.85f);
                Lane = pendingLane;
            }
            pendingLane = -1;
            if (Finished) Lane = 0;
            float feet = Collider != null ? transform.position.y - Collider.bounds.min.y : 1f;
            float baseY = level.baseGroundY + feet;
            float target = baseY + (Lane == 1 ? GalaxyLaneLift : -0.04f);
            v.y = Mathf.Clamp((target - transform.position.y) * 30f, -22f, 22f);   // snappy: ~0.15 s lane to lane
            rb.gravityScale = 0f;
            rb.linearVelocity = v;
            SweepBoxes();
        }

        /// <summary>At a few hundred m/s a physics step moves ~6 m and a box's trigger can be skipped: take every box
        /// whose spot the body passed through since the last step (same rule as the trigger: one per runner).</summary>
        void SweepBoxes()
        {
            float x = transform.position.x;
            if (!IsRunning || Collider == null) { lastSweepX = x; return; }
            float from = float.IsNaN(lastSweepX) ? x : lastSweepX;
            lastSweepX = x;
            var b = Collider.bounds;
            for (int i = 0; i < MysteryBox.Live.Count; i++)
            {
                var box = MysteryBox.Live[i];
                if (box == null) continue;
                Vector3 p = box.transform.position;
                if (p.x < from - 0.7f || p.x > b.max.x + 0.6f) continue;
                if (p.y < b.min.y - 0.55f || p.y > b.max.y + 0.55f) continue;
                if (!box.TakenBy(this)) TakeBox(box);
            }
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
            if (IsDead || JustPlaced) return;
            var hzc = c.collider.GetComponentInParent<Hazard>();
            if (hzc != null && hzc.IsArmedFor(this)) { if (ShieldBlocks(c.collider) || Time.time < reviveGraceUntil) return; DeathBy = hzc.name; Die("hazard"); return; }

            for (int i = 0; i < c.contactCount; i++)
            {
                Vector2 n = c.GetContact(i).normal;
                if (n.y * GravityDir > 0.5f) { groundedThisStep = true; groundCol = c.collider; }
                else if (n.y * GravityDir < -0.5f && c.collider.GetComponent<Overhang>() != null)
                {
                    // SPARTA: head into the overhang's rock - stunned, and down we go where we are
                    if (Knock(0.6f, 0f)) Sound(Sfx.PassRock, 0.8f, 1f);
                }
                else if (IsRunning && n.x < -0.7f && c.collider.GetComponent<CastleSlab>() == null)   // a castle slab's side: you just drop
                {
                    var soft = c.collider.GetComponentInParent<SoftWall>();
                    if (soft != null) { Bump(soft); return; }   // SPARTA: a phalanx front / wicker wall is a bump, not a crash
                    if (c.collider.name == "Door" && ShieldBlocks(c.collider)) return;   // shield breaks through a closed door
                    Die("wall"); return;
                }
            }
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (IsDead || JustPlaced) return;
            var hz = other.GetComponentInParent<Hazard>();
            if (hz != null && hz.IsArmedFor(this)) { if (ShieldBlocks(other) || Time.time < reviveGraceUntil) return; DeathBy = hz.name; Die("hazard"); return; }
            if (!IsRunning) return;
            if (CastleTrigger(other)) return;

            var soap = other.GetComponentInParent<Soap>();
            if (soap != null) { if (soap.TryStep(this)) Slip(soap.Style); return; }

            var box = other.GetComponentInParent<MysteryBox>();
            if (box != null) { TakeBox(box); return; }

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
            Sound(pad.name == "ShieldLaunch" && AudioManager.Has(Sfx.PassLaunch) ? Sfx.PassLaunch : Sfx.JumpHigh);
        }

        /// <summary>Why the last crash happened ("hazard", "fell", "caught"...; for the bot tests).</summary>
        public string DeathReason { get; private set; }
        /// <summary>HARD bot match: this bot always makes it to the finish (a crash brings it back like a second life).</summary>
        [System.NonSerialized] public bool keepGoing;
        float stuckFor;
        Collider2D groundCol;
        /// <summary>What we stand on (null in the air).</summary>
        public Collider2D GroundCollider { get { return IsGrounded ? groundCol : null; } }
        /// <summary>Test counters (SPARTA): PHALANX PUSH jumps, soft-wall bumps.</summary>
        public static int PhalanxPushes, Bumps;
        float bumpedAt = -10f;
        int bumpRun;
        readonly RaycastHit2D[] bumpHits = new RaycastHit2D[8];
        /// <summary>When we last bumped a SoftWall (bots jump it again once the stun is over).</summary>
        public float BumpedAt { get { return bumpedAt; } }

        /// <summary>Ran into a SoftWall: a short stun and pushed back a little (then jump it).</summary>
        void Bump(SoftWall w)
        {
            if (!w.liftOnto) { Knock(w.stun, w.knock); return; }
            if (liftBlock != null) return;   // already waiting to be hauled up (we stay pressed against the shields)
            // a phalanx front: stunned, then hauled up onto the shields
            var block = w.GetComponent<PhalanxBlock>();
            if (block != null && Knock(w.stun, 0f)) { liftBlock = block; liftAt = Time.time + w.stun; }
        }
        PhalanxBlock liftBlock;
        float liftAt;

        /// <summary>SPARTA: the hoplites haul a bumped runner up onto their block (see Bump).</summary>
        void LiftStep()
        {
            if (liftBlock == null || Time.time < liftAt) return;
            var b = liftBlock;
            liftBlock = null;
            if (IsDead || !IsRunning || b == null) return;
            bumpedAt = -10f;
            float rim = b.transform.position.y + PhalanxBlock.RimLow;
            rb.position = new Vector2(b.transform.position.x + 0.6f, rim + 1.05f);
            rb.linearVelocity = new Vector2(0f, 0f);
            bumpRun = 0;
            if (isLocalPlayer) { Particles.Burst(transform.position, SpartaLook.BronzeGlow, 10, 3f, 0.15f, 0.4f, Particles.Tex.Spark); Sound(AudioManager.Has(Sfx.PassPush) ? Sfx.PassPush : Sfx.JumpHigh, 0.6f, 1.1f); }
        }

        /// <summary>SPARTA: knocked (a soft wall, the sea surge, the overhang's rock): stunned for `stun` s and pushed
        /// back `back` m (0 = we just stop and drop). False if we were knocked a moment ago.</summary>
        public bool Knock(float stun, float back)
        {
            if (Time.time - bumpedAt < 0.3f || IsDead || !IsRunning) return false;
            // the third knock in a row within a few seconds: we're not getting over it - a crash beats a loop
            bumpRun = Time.time - bumpedAt < 3f ? bumpRun + 1 : 1;
            bumpedAt = Time.time;
            Bumps++;
            if (bumpRun >= 3) { DeathBy = "SoftWall"; Die("wall"); return false; }
            // pushed back - but never into something behind us (the step / block we just came off: inside a collider
            // the physics pushes you out anywhere, even down through the road)
            int n = back > 0f ? rb.Cast(Vector2.left, bumpHits, back + 0.05f) : 0;
            for (int i = 0; i < n; i++)
                if (!bumpHits[i].collider.isTrigger && bumpHits[i].normal.x > 0.5f) back = Mathf.Min(back, bumpHits[i].distance - 0.05f);
            if (back > 0f) rb.position += new Vector2(-back, 0f);
            rb.linearVelocity = new Vector2(0f, Mathf.Min(0f, rb.linearVelocity.y));
            StartStun(StunKind.Slipped, stun);
            if (isLocalPlayer) CameraFollow.Shake(0.15f, 0.2f);
            return true;
        }

        /// <summary>SPARTA "Aspis": one more shield layer (as a SHIELD box gives, without being a box). False if full.</summary>
        public bool AddShieldLayer()
        {
            if (ShieldLayers >= BoxEffects.MaxShields) return false;
            ShieldLayers++;
            shieldUntil = Time.time + BoxEffects.EffectSeconds;
            if (isLocalPlayer) AudioManager.Play(Sfx.SpShieldOn);
            UpdateShieldVisual();
            return true;
        }
        /// <summary>Top of the plain floor we last ran on (castle second life; NaN = none yet).</summary>
        public float LastFloorTop { get; private set; }
        /// <summary>The hazard that did it (its object name), if one did.</summary>
        public string DeathBy { get; private set; }

        public void Die(string reason)
        {
            if (IsDead) return;
            if (Finished && reason != "cap") return;   // past the finish line nothing can hurt you
            // (a HARD bot match's anchor bots always get another go, like an endless second life)
            if (IsRunning && (Effect == BoxEffect.SecondLife || keepGoing) && reason != "cap" && Revive()) return;
            ClearIce();
            EndHang();
            IsDead = true;
            DeathReason = reason;
            IsRunning = false;
            // a crash ends any effect: no shield bubble or badge hanging around the wreck
            Effect = BoxEffect.None;
            ClearStun();
            DropShield();
            UpdateBadge();
            Vector2 vel = rb.linearVelocity;
            rb.simulated = false;
            if (isLocalPlayer) { AudioManager.Play(LookSound(Sfx.Crash)); GameSettings.Buzz(); }
            else AudioManager.Play(LookSound(Sfx.Crash), 0.45f, UnityEngine.Random.Range(0.85f, 0.95f));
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
