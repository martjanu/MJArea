using System.Collections.Generic;
using Fusion;
using UnityEngine;

namespace MJArena.Net
{
    /// <summary>
    /// One per player in the session. The owner copies its local runner into it;
    /// everyone else draws it as a see-through "ghost" stickman.
    /// </summary>
    public class NetPlayer : NetworkBehaviour
    {
        public static readonly List<NetPlayer> All = new List<NetPlayer>();
        public static NetPlayer Local { get; private set; }

        [Networked] public NetworkString<_16> Nick { get; set; }
        [Networked] public int RunId { get; set; }
        [Networked] public NetworkBool Running { get; set; }
        [Networked] public NetworkBool Dead { get; set; }
        [Networked] public float DeathDistance { get; set; }
        [Networked] public NetworkBool Grounded { get; set; }
        [Networked] public float Speed { get; set; }
        [Networked] public NetworkBool Hidden { get; set; }
        [Networked] public NetworkBool Ready { get; set; }
        /// <summary>Running upside down (gravity gate).</summary>
        [Networked] public NetworkBool Flipped { get; set; }
        /// <summary>Last one standing who ran past the furthest crash: won the run and stopped.</summary>
        [Networked] public NetworkBool Outran { get; set; }
        /// <summary>Mystery box effect right now (BoxEffect) and how much of it is left (0..1) - for the badge over the ghost.</summary>
        [Networked] public byte EffectId { get; set; }
        [Networked] public float EffectLeft { get; set; }
        /// <summary>Track switches (buttons, crumbling platforms) this player triggered in the current run (ring buffer).</summary>
        [Networked, Capacity(SwitchCapacity)] public NetworkArray<int> Switches => default;
        [Networked] public int SwitchCount { get; set; }
        const int SwitchCapacity = 32;

        [Tooltip("Ghost glow and transparency for other players.")]
        public float ghostGlow = 1.6f;
        [Range(0f, 1f)] public float ghostAlpha = 0.6f;

        public StickmanVisual ghost;

        static readonly Color[] Palette =
        {
            new Color(1f, 0.24f, 0.66f),  // magenta
            new Color(1f, 0.82f, 0.24f),  // yellow
            new Color(0.55f, 1f, 0.3f),   // lime
            new Color(1f, 0.55f, 0.2f),   // orange
            new Color(0.65f, 0.45f, 1f),  // violet
            new Color(1f, 1f, 1f),        // white
            new Color(1f, 0.32f, 0.32f),  // red
            new Color(0.4f, 1f, 0.72f),   // mint
            new Color(0.38f, 0.55f, 1f),  // blue
            new Color(1f, 0.62f, 0.86f),  // pink
            new Color(1f, 0.78f, 0.58f),  // peach
            new Color(0.82f, 0.72f, 1f),  // lavender
            new Color(0.85f, 1f, 0.45f),  // chartreuse
            new Color(0.78f, 0.36f, 1f),  // purple
            new Color(1f, 0.42f, 0.5f),   // coral
        };

        RunnerController localRunner;
        bool ghostShattered;
        float lead;   // how far the ghost is drawn ahead of the (delayed) network position

        // Where the ghost is drawn: a moment in the past of this player's (estimated) real path, so
        // your own runner is always a bit ahead of the crowd and the others don't sit on top of each
        // other. Replaying the real path keeps their jumps lined up with the obstacles.
        struct Sample { public float t; public Vector3 pos; public bool grounded, flipped; }
        readonly List<Sample> trail = new List<Sample>();
        Vector3 shownPos;
        bool hasShown;
        float deadSince = -1f;
        LineRenderer shieldBubble;
        GameObject ghostIce;
        byte lastEffect;
        /// <summary>How far behind you (in metres) other players are drawn: base + a bit more per player.
        /// Replaying their real path that far back keeps their jumps on the obstacles.</summary>
        public const float TrailBase = 3f, TrailStep = 0.6f;

        /// <summary>
        /// Other players arrive a little late over the network; we estimate where they really are
        /// (network position + speed x delay), then draw them a short moment behind that.
        /// </summary>
        public Vector3 DisplayPosition { get { return HasStateAuthority || !hasShown ? transform.position + new Vector3(lead, 0f, 0f) : shownPos; } }
        public Transform DisplayTransform { get { return ghost != null && !HasStateAuthority ? ghost.transform : transform; } }
        const float MaxLeadSeconds = 0.4f;

        /// <summary>This player's place in the queue behind you (0 = right behind), stable for the match.</summary>
        int TrailSlot()
        {
            int slot = 0;
            foreach (var p in All)
                if (p != null && p != this && !p.HasStateAuthority && p.Object != null && p.Object.IsValid && p.Owner.PlayerId < Owner.PlayerId) slot++;
            return slot;
        }

        public PlayerRef Owner { get { return Object.StateAuthority; } }
        public string NickText { get { return Nick.ToString(); } }
        public Color PlayerColor { get { return Palette[Mathf.Abs(Owner.PlayerId) % Palette.Length]; } }

        public static NetPlayer Find(PlayerRef player)
        {
            foreach (var p in All) if (p != null && p.Object != null && p.Object.IsValid && p.Owner == player) return p;
            return null;
        }

        public override void Spawned()
        {
            All.Add(this);
            if (ghost == null) ghost = GetComponentInChildren<StickmanVisual>(true);

            if (HasStateAuthority)
            {
                Local = this;
                Nick = MultiplayerGame.LocalNick;
                localRunner = FindFirstObjectByType<RunnerController>();
                if (ghost != null) ghost.gameObject.SetActive(false);
            }
            else if (ghost != null)
            {
                ghost.SetColor(PlayerColor, ghostGlow, ghostAlpha);
                ghost.SetSortingOffset(-10);   // your own stickman is always drawn in front
            }
        }

        EffectBadge badge;

        /// <summary>The point on the recorded path that is `back` metres (along x) behind its end.</summary>
        Sample SampleBehind(float back)
        {
            if (trail.Count == 0) return new Sample { t = Time.time, pos = transform.position, grounded = Grounded, flipped = Flipped };
            float x = trail[trail.Count - 1].pos.x - back;
            if (x <= trail[0].pos.x) return trail[0];
            for (int i = trail.Count - 1; i >= 1; i--)
            {
                var a = trail[i - 1]; var b = trail[i];
                if (a.pos.x > x) continue;
                float k = b.pos.x > a.pos.x ? (x - a.pos.x) / (b.pos.x - a.pos.x) : 1f;
                return new Sample { t = Mathf.Lerp(a.t, b.t, k), pos = Vector3.Lerp(a.pos, b.pos, k), grounded = k < 0.5f ? a.grounded : b.grounded, flipped = k < 0.5f ? a.flipped : b.flipped };
            }
            return trail[trail.Count - 1];
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            if (badge != null) Destroy(badge.gameObject);
            All.Remove(this);
            if (Local == this) Local = null;
        }

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority || localRunner == null) return;
            transform.position = localRunner.transform.position;
            Running = localRunner.IsRunning;
            Grounded = localRunner.IsGrounded;
            Speed = localRunner.CurrentSpeed;
            Flipped = localRunner.GravityDir < 0f;
            EffectId = (byte)(localRunner.IsRunning && !localRunner.IsDead ? localRunner.Effect : BoxEffect.None);
            EffectLeft = localRunner.EffectFraction;
        }

        public override void Render()
        {
            if (HasStateAuthority || ghost == null) return;

            float target = 0f;
            if (Running && !Dead && !Hidden)
            {
                float delay = Mathf.Clamp((float)(Runner.LocalRenderTime - Runner.RemoteRenderTime), 0f, MaxLeadSeconds);
                target = Speed * delay;
            }
            // ease in/out so a sudden change (start, stop) doesn't make the ghost jump
            lead = Mathf.MoveTowards(lead, target, Mathf.Max(2f, Speed) * 2f * Time.deltaTime);
            if (Dead) lead = 0f;   // crashed: the wreck is exactly where it happened

            // record the estimated real path, then draw the ghost a little in the past of it
            float now = Time.time;
            Vector3 real = transform.position + new Vector3(lead, 0f, 0f);
            if (trail.Count > 0 && Mathf.Abs(real.x - trail[trail.Count - 1].pos.x) > 6f) trail.Clear();   // new run / sent back: no sliding across
            if (trail.Count == 0 || real.x > trail[trail.Count - 1].pos.x + 0.01f || Mathf.Abs(real.y - trail[trail.Count - 1].pos.y) > 0.01f)
                trail.Add(new Sample { t = now, pos = real, grounded = Grounded, flipped = Flipped });
            float behind = TrailBase + TrailStep * TrailSlot();
            // crashed: the ghost keeps running the remaining way to the wreck instead of hanging back
            if (Dead && deadSince < 0f) deadSince = now;
            if (!Dead) deadSince = -1f;
            if (Dead) behind = Mathf.Max(0f, behind - Mathf.Max(Speed, 4f) * (now - deadSince));
            while (trail.Count > 2 && trail[1].pos.x < trail[trail.Count - 1].pos.x - behind - 1f) trail.RemoveAt(0);
            Sample shown = SampleBehind(behind);
            shownPos = shown.pos;
            hasShown = true;
            ghost.transform.position = shownPos;
            bool wreckReached = Dead && behind <= 0.01f;   // the drawn ghost has reached the crash spot

            bool show = !Hidden;
            if (ghost.gameObject.activeSelf != show) ghost.gameObject.SetActive(show);
            ghost.SetState(shown.grounded, Speed, Running || (Dead && !wreckReached));
            var sc = ghost.transform.localScale;
            float wantY = Mathf.Abs(sc.y) * (shown.flipped ? -1f : 1f);
            if (!Mathf.Approximately(sc.y, wantY)) ghost.transform.localScale = new Vector3(sc.x, wantY, sc.z);

            // shield: the same bubble you see on yourself; a pop when it breaks
            bool shieldOn = show && !Dead && EffectId == (byte)BoxEffect.Shield;
            if (shieldOn && shieldBubble == null)
                shieldBubble = NeonDraw.Line(ghost.transform, "ShieldBubble", NeonDraw.Hdr(BoxEffects.ColorOf(BoxEffect.Shield), 1.8f, 0.8f), 0.06f, true,
                    NeonDraw.CirclePoints(new Vector2(0f, 0.1f), 1.25f, 28), 22);
            if (shieldBubble != null && shieldBubble.gameObject.activeSelf != shieldOn) shieldBubble.gameObject.SetActive(shieldOn);
            if (lastEffect == (byte)BoxEffect.Shield && EffectId == 0 && show && !Dead)
                Explosion.Spawn(ghost.transform.position, BoxEffects.ColorOf(BoxEffect.Shield), 1.8f, 0.4f);
            lastEffect = EffectId;

            // frozen: the ice block around the ghost
            bool iceOn = show && !Dead && EffectId == (byte)BoxEffect.Freeze && Speed < 0.1f;
            if (iceOn && ghostIce == null)
            {
                ghostIce = new GameObject("Ice");
                ghostIce.transform.SetParent(ghost.transform, false);
                var ic = BoxEffects.ColorOf(BoxEffect.Freeze);
                NeonDraw.Fill(ghostIce.transform, "Fill", new Vector2(0f, 0.05f), new Vector2(1.5f, 2.2f), new Color(ic.r, ic.g, ic.b, 0.22f), 5);
                NeonDraw.Line(ghostIce.transform, "Edge", NeonDraw.Hdr(ic, 1.6f, 0.8f), 0.06f, true, NeonDraw.RectPoints(new Vector2(0f, 0.05f), new Vector2(1.5f, 2.2f)), 12);
            }
            if (!iceOn && ghostIce != null) { Destroy(ghostIce); ghostIce = null; }

            // the box effect this player has right now, over its head
            bool badgeOn = show && !Dead && Running && EffectId != 0;
            if (badgeOn && badge == null) badge = EffectBadge.Create(ghost.transform);
            if (badge != null) badge.Show(badgeOn ? (BoxEffect)EffectId : BoxEffect.None, EffectLeft, Flipped);

            if (wreckReached && !ghostShattered)
            {
                ghost.Shatter(new Vector2(Speed, 0f));
                ghostShattered = true;
            }
            else if (!Dead && ghostShattered)
            {
                ghost.ResetVisual();
                ghostShattered = false;
            }
        }

        // ---- called by the owner ----

        public void ResetForRun(int runId, bool hidden)
        {
            if (!HasStateAuthority) return;
            RunId = runId;
            Dead = hidden;
            DeathDistance = 0f;
            Hidden = hidden;
            Running = false;
            Flipped = false;
            Outran = false;
            EffectId = 0;
            EffectLeft = 0f;
            SwitchCount = 0;
            if (localRunner != null) transform.position = localRunner.transform.position;
        }

        public void SetReady(bool ready)
        {
            if (HasStateAuthority) Ready = ready;
        }

        public void SetNick(string nick)
        {
            if (HasStateAuthority) Nick = nick;
        }

        /// <summary>Host asks this player to leave. Runs on the kicked player's machine.</summary>
        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        public void RPC_Kick(RpcInfo info = default)
        {
            var ms = MatchState.Instance;
            if (ms == null || info.Source != ms.Host) return;
            if (MultiplayerGame.Instance != null) MultiplayerGame.Instance.KickedByHost();
        }

        public void ReportSwitch(int id)
        {
            if (!HasStateAuthority) return;
            Switches.Set(SwitchCount % SwitchCapacity, id);
            SwitchCount++;
        }

        public bool HasSwitch(int id)
        {
            int n = Mathf.Min(SwitchCount, SwitchCapacity);
            for (int i = 0; i < n; i++) if (Switches[i] == id) return true;
            return false;
        }

        public void ReportOutran()
        {
            if (HasStateAuthority) Outran = true;
        }

        public void ReportDeath(float distance)
        {
            if (!HasStateAuthority) return;
            DeathDistance = distance;
            Dead = true;
        }
    }
}
