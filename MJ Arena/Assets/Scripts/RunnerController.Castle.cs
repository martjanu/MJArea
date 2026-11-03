using UnityEngine;

namespace MJArena
{
    // DARK MAGE CASTLE 2.5 km: hanging on a chandelier, the magic book's frog, mirrors and doors that move you.
    public partial class RunnerController
    {
        /// <summary>The chandelier this runner is swinging on (null = not hanging).</summary>
        public Chandelier Hanging { get; private set; }
        float hangTheta, hangOmega, hangSince;
        /// <summary>The last frog stun came from a castle magic book (not a rival's DARK MAGE soap).</summary>
        public bool CursedByBook { get; private set; }

        public float HangTheta { get { return hangTheta; } }
        public float HangOmega { get { return hangOmega; } }
        public float HangSecondsLeft { get { return Hanging != null ? Mathf.Max(0f, Chandelier.HangSeconds - (Time.time - hangSince)) : 0f; } }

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
            if (Time.time - lastJumpPressedTime <= jumpBufferTime) { LetGo(true); return false; }
            if (Time.time - hangSince >= Chandelier.HangSeconds) { LetGo(false); return false; }
            float dt = Time.fixedDeltaTime;
            Chandelier.Step(ref hangTheta, ref hangOmega, GravityUp, dt);
            Vector2 target = Hanging.CenterAt(hangTheta);
            rb.gravityScale = 0f;
            rb.linearVelocity = (target - rb.position) / dt;
            return true;
        }

        void StartHang(Chandelier ch, Vector2 c)
        {
            Hanging = ch;
            ch.Grab(this);
            Vector2 d = c - ch.pivot;
            hangTheta = Mathf.Atan2(d.x, -d.y);
            // the swing keeps your running speed: the same throw for everyone who grabs it the same way
            float v = level != null ? level.SpeedAt(Distance) * BoostFactor() * EffectSpeedFactor() * JoltFactor : CurrentSpeed;
            hangOmega = v / Chandelier.Radius;
            hangSince = Time.time;
            lastJumpPressedTime = -10f;
            canCutJump = false;
            Sound(Sfx.Land, 0.8f, 1.3f);
        }

        /// <summary>Lets go of the chandelier: thrown (a tap) or just dropping (held on too long).</summary>
        void LetGo(bool thrown)
        {
            var ch = Hanging;
            EndHang();
            lastJumpPressedTime = -10f;
            lastGroundedTime = -10f;
            canCutJump = false;   // a throw is always the whole throw (the same for a tap and a hold)
            highJumpPlayed = true;
            airborneSince = Time.time;
            rb.linearVelocity = new Vector2(CurrentSpeed, thrown ? (ch.up ? Chandelier.UpKick : jumpVelocity) : 0f);
            if (thrown) Sound(ch.up ? Sfx.JumpHigh : Sfx.Jump, 0.9f, ch.up ? 1.1f : 1f);
        }

        /// <summary>What a throw from here would do (bots decide when to let go with this).</summary>
        public bool ThrowWouldLand()
        {
            if (Hanging == null) return false;
            return Hanging.ThrowLands(rb.position, CurrentSpeed, Hanging.up ? Chandelier.UpKick : jumpVelocity, GravityUp, GravityDown);
        }

        void EndHang()
        {
            if (Hanging != null) Hanging.LetGo(this);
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

        /// <summary>A mirror or a door moved us (the same safe path as a teleport: queued triggers are ignored).</summary>
        void Warp(Vector3 spot)
        {
            EndHang();
            Vector3 from = transform.position;
            PlaceAt(spot);
            TeleportFx.Play(from, spot, Outfit != null ? Outfit.look[CosmeticSlot.Teleport] : 0);
            Sound(Sfx.FxRevive, 0.6f, 1.4f);
        }

        /// <summary>The castle's triggers. True if `other` was one of them.</summary>
        bool CastleTrigger(Collider2D other)
        {
            var book = other.GetComponentInParent<MagicBook>();
            if (book != null) { if (book.TryUse(this)) Curse(); return true; }
            var mirror = other.GetComponentInParent<CastleMirror>();
            if (mirror != null) { if (mirror.TryUse(this)) Warp(mirror.destination); return true; }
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
