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

        /// <summary>
        /// Other players arrive a little late over the network, so their ghost would trail behind where
        /// they really are. While they run we draw them ahead by speed x that delay (capped).
        /// </summary>
        public Vector3 DisplayPosition { get { return transform.position + new Vector3(lead, 0f, 0f); } }
        public Transform DisplayTransform { get { return ghost != null && !HasStateAuthority ? ghost.transform : transform; } }
        const float MaxLeadSeconds = 0.4f;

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
            if (Dead) lead = 0f;   // crashed: show the wreck exactly where it happened
            ghost.transform.localPosition = new Vector3(lead, 0f, 0f);

            bool show = !Hidden;
            if (ghost.gameObject.activeSelf != show) ghost.gameObject.SetActive(show);
            ghost.SetState(Grounded, Speed, Running);
            var sc = ghost.transform.localScale;
            float wantY = Mathf.Abs(sc.y) * (Flipped ? -1f : 1f);
            if (!Mathf.Approximately(sc.y, wantY)) ghost.transform.localScale = new Vector3(sc.x, wantY, sc.z);

            // the box effect this player has right now, over its head
            bool badgeOn = show && !Dead && Running && EffectId != 0;
            if (badgeOn && badge == null) badge = EffectBadge.Create(ghost.transform);
            if (badge != null) badge.Show(badgeOn ? (BoxEffect)EffectId : BoxEffect.None, EffectLeft, Flipped);

            if (Dead && !ghostShattered)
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
