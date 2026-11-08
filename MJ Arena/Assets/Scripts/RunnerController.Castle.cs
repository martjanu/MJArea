using UnityEngine;

namespace MJArena
{
    // DARK MAGE CASTLE 2.5 km: hanging on a chandelier, the magic book's frog, mirrors and doors that move you.
    public partial class RunnerController
    {
        /// <summary>The chandelier this runner is swinging on (null = not hanging).</summary>
        public Chandelier Hanging { get; private set; }
        Chandelier.HangState hang;
        /// <summary>The last frog stun came from a castle magic book (not a rival's DARK MAGE soap).</summary>
        public bool CursedByBook { get; private set; }

        /// <summary>The swing so far (bots copy it to work out when to let go).</summary>
        public Chandelier.HangState Hang { get { return hang; } }

        public float GravityUp { get { return Mathf.Abs(Physics2D.gravity.y) * gravityScale; } }
        public float GravityDown { get { return GravityUp * fallGravityMultiplier; } }

        /// <summary>Grabbing, swinging on and letting go of a chandelier. True when it moved the runner this step
        /// (the normal running / jumping code is skipped then).</summary>
        bool ChandelierStep()
        {
            if (Hanging == null)
            {
                if (!IsRunning || IsGrounded || frozen || IsStunned || GravityDir < 0f || Chandelier.All.Count == 0) return false;
                Vector2 c = rb.position;
                foreach (var ch in Chandelier.All)
                    if (ch != null && ch.CanGrab(this, c)) { StartHang(ch, c); break; }
                if (Hanging == null) return false;
            }
            CurrentSpeed = level != null ? level.SpeedAt(Distance) * BoostFactor() * EffectSpeedFactor() * JoltFactor : 0f;
            if (Time.time - lastJumpPressedTime <= jumpBufferTime)
            {
                if (Hanging.CanLetGo(hang)) { LetGo(true); return false; }
                lastJumpPressedTime = -10f;   // swinging back: a tap does nothing
            }
            if (hang.done) { LetGo(false); return false; }
            float dt = Time.fixedDeltaTime;
            Chandelier.Step(ref hang, Hanging.pump, GravityUp, dt);
            // one swing for everyone on it: the first one on it moves it, the others go with it
            if (Hanging.Driver == this) Hanging.Drive(hang.theta, hang.omega);
            else { hang.theta = Hanging.theta; hang.omega = Hanging.omega; }
            if (Time.time >= nextSwingReport && Hanging.Driver == this)
            {
                nextSwingReport = Time.time + 0.1f;
                if (Chandelier.Moved != null) Chandelier.Moved(this, Hanging, true);
            }
            Vector2 target = Hanging.CenterAt(hang.theta);
            rb.gravityScale = 0f;
            rb.linearVelocity = (target - rb.position) / dt;
            return true;
        }

        void StartHang(Chandelier ch, Vector2 c)
        {
            bool shared = ch.HasHangers;
            Hanging = ch;
            ch.Grab(this);
            // you catch it where it is: at its angle now (someone may have left it swinging)
            hang = new Chandelier.HangState { theta = ch.theta };
            if (shared) hang.omega = ch.omega;   // someone is already on it: you swing along with them
            else
            {
                // the swing keeps your running speed: the same throw for everyone who grabs it the same way
                float v = level != null ? level.SpeedAt(Distance) * BoostFactor() * EffectSpeedFactor() * JoltFactor : CurrentSpeed;
                hang.omega = (rb.linearVelocity.x < -0.5f ? -v : v) / Chandelier.Radius;   // (flying back into it: swinging back)
                ch.Drive(hang.theta, hang.omega);
            }
            nextSwingReport = Time.time + 0.1f;
            if (Chandelier.Moved != null) Chandelier.Moved(this, ch, true);
            lastJumpPressedTime = -10f;
            canCutJump = false;
            Sound(Sfx.Land, 0.8f, 1.3f);
        }

        /// <summary>Lets go of the chandelier: thrown (a tap) or just dropping (held on too long).</summary>
        void LetGo(bool thrown)
        {
            var ch = Hanging;
            bool pumped = hang.pumped;
            int dir = thrown ? ch.ThrowDir(hang) : 1;
            float vx = thrown ? ch.ThrowVx(hang, CurrentSpeed) : CurrentSpeed;
            if (dir == 0) thrown = false;   // (a tilting chandelier hanging nearly straight down: you just drop)
            EndHang();
            lastJumpPressedTime = -10f;
            lastGroundedTime = -10f;
            canCutJump = false;   // a throw is always the whole throw (the same for a tap and a hold)
            highJumpPlayed = true;
            airborneSince = Time.time;
            rb.linearVelocity = new Vector2(vx, thrown ? ch.Kick(pumped, jumpVelocity) : 0f);
            // the swing's forward speed carries you until you land
            throwBonusVx = vx - CurrentSpeed;
            throwAt = Time.time;
            if (thrown) Sound(ch.up ? Sfx.JumpHigh : Sfx.Jump, 0.9f, ch.up ? 1.1f : 1f);
            else if (dir == 0) Sound(Sfx.Land, 0.5f, 0.8f);
        }

        /// <summary>What a throw from here would do (bots decide when to let go with this).</summary>
        public bool ThrowWouldLand()
        {
            if (Hanging == null) return false;
            return Hanging.CanLetGo(hang) && Hanging.ThrowDir(hang) != 0 && Hanging.ThrowLands(rb.position, Hanging.ThrowVx(hang, CurrentSpeed), Hanging.Kick(hang.pumped, jumpVelocity), GravityUp, GravityDown);
        }

        float throwBonusVx, throwAt, nextSwingReport;

        /// <summary>Extra forward speed from a chandelier throw, until we land (negative: thrown back, or dropping straight down).</summary>
        float ThrowBonus()
        {
            if (throwBonusVx != 0f && IsGrounded && Time.time - throwAt > 0.1f) throwBonusVx = 0f;
            return throwBonusVx;
        }

        void EndHang()
        {
            throwBonusVx = 0f;
            if (Hanging != null)
            {
                var ch = Hanging;
                bool driver = ch.Driver == this;
                ch.LetGo(this);
                // let go: it swings on from where we left it (and calms down) - for everyone
                if (driver && !ch.HasHangers) { ch.Drive(hang.theta, hang.omega); ch.Released(); if (Chandelier.Moved != null) Chandelier.Moved(this, ch, false); }
            }
            Hanging = null;
        }

        /// <summary>Stepped on a castle magic book: a frog for MagicBook.FrogSeconds. A SHIELD takes it instead.</summary>
        public void Curse()
        {
            if (!CanBeHit) return;
            CursedByBook = true;
            if (HasShield) { BreakShield(); return; }
            StartStun(StunKind.Cursed, MagicBook.FrogSeconds);
        }

        /// <summary>How many times a castle pursuer caught this runner (online: the ghost strikes on a change).</summary>
        public int Catches { get; private set; }
        /// <summary>The castle pursuer after this runner right now: 0 none, 1 boulder, 2 spirit (sent online, so someone
        /// spectating this runner sees it) and where it is.</summary>
        public int PursuerKind { get; private set; }
        public Vector3 PursuerPos { get; private set; }
        public void SetPursuer(int kind, Vector3 pos) { PursuerKind = kind; PursuerPos = pos; }

        /// <summary>Caught by a castle chase (boulder / spirit): a SHIELD breaks instead, else a crash (second life as usual).
        /// Everyone sees a big DARK MAGE lightning strike on the runner (the pursuer itself only its own player sees).</summary>
        public void CaughtBy(string why, bool strike = true)
        {
            if (!CanBeHit) return;
            Catches++;
            if (strike) LightningFx.Strike(transform.position, Cosmetics.DarkMage(CosmeticSlot.Lightning), 2f);
            else Particles.Burst(transform.position, SpartaLook.Ember, 24, 6f, 0.2f, 0.6f, Particles.Tex.Smoke);
            if (HasShield) { BreakShield(); return; }
            Die(why);
        }

        /// <summary>A mirror or a door moved us (the same safe path as a teleport: queued triggers are ignored).</summary>
        void Warp(Vector3 spot)
        {
            EndHang();
            Vector3 from = transform.position;
            PlaceAt(spot);
            TeleportFx.Play(from, spot, Outfit != null ? Outfit.look[CosmeticSlot.Teleport] : 0);
            Sound(Sfx.FxRevive, 0.6f, 1.4f);
        }

        /// <summary>A hazard that turns dangerous while we're already in it (rhythmic spikes rising under us).</summary>
        void OnTriggerStay2D(Collider2D other)
        {
            if (IsDead || JustPlaced || !IsRunning) return;
            var hz = other.GetComponentInParent<Hazard>();
            if (hz == null || hz.armedFor == null || !hz.IsArmedFor(this)) return;
            if (ShieldBlocks(other) || Time.time < reviveGraceUntil) return;
            DeathBy = hz.name;
            Die("hazard");
        }

        /// <summary>The castle's triggers. True if `other` was one of them.</summary>
        bool CastleTrigger(Collider2D other)
        {
            var book = other.GetComponentInParent<MagicBook>();
            if (book != null) { if (book.TryUse(this)) Curse(); return true; }
            var mirror = other.GetComponentInParent<CastleMirror>();
            if (mirror != null)
            {
                if (mirror.TryUse(this))
                {
                    Warp(mirror.DestinationFor());   // (a mystery mirror: another floor, back or forward - at random)
                    if (mirror.givesEffect) OpenBox(BoxEffects.Random(Sprint));   // ...and a box's effect with it
                }
                return true;
            }
            var door = other.GetComponentInParent<CastleDoor>();
            if (door != null) { if (door.TryUse(this)) Warp(door.destination); return true; }
            return false;
        }

        /// <summary>Second life / a new run: every castle gadget from x on works for this runner again.</summary>
        void ResetCastleFor(float x)
        {
            foreach (var c in Chandelier.All) if (c != null && c.transform.position.x > x - 1f) c.ResetFor(this);
            foreach (var b in MagicBook.All) if (b != null && b.transform.position.x > x - 0.5f) b.ResetFor(this);
            foreach (var m in CastleMirror.All) if (m != null && m.transform.position.x > x - 0.5f) m.ResetFor(this);
            foreach (var d in CastleDoor.All) if (d != null && d.transform.position.x > x - 0.5f) d.ResetFor(this);
        }
    }
}
