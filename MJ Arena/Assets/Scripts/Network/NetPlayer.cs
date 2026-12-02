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
        /// <summary>Goes up whenever a player spawns or leaves (lets caches know the list changed).</summary>
        public static int RosterVersion { get; private set; }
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
        /// <summary>Bots added by the host: 1, 2, 3... (0 = a real player). The host runs them like bot-match bots.</summary>
        [Networked] public int BotId { get; set; }
        public bool IsBot { get { return BotId != 0; } }
        /// <summary>Fake PlayerRefs for bots, so match rules can key on them like on real players.</summary>
        public const int BotRefBase = 1000;
        public static PlayerRef BotRef(int botId) { return PlayerRef.FromEncoded(BotRefBase + botId); }
        public static bool IsBotRef(PlayerRef p) { return p.RawEncoded >= BotRefBase; }
        BotBrain botBrain;
        float botStartAt = -1f;
        /// <summary>Tick when this player crossed the finish line (0 = not yet). Earlier tick = better place.</summary>
        [Networked] public int FinishTick { get; set; }
        public bool Finished { get { return FinishTick != 0; } }
        /// <summary>The exact network time (seconds) this player crossed the line - finer than a tick, used for places.</summary>
        [Networked] public float FinishTime { get; set; }
        [Networked] public float EffectLeft { get; set; }
        /// <summary>Struck / slipped / jolted right now (a StunKind), so everyone sees the animation.</summary>
        [Networked] public byte StunId { get; set; }
        /// <summary>The LIGHTNING style of the strike that shocked them, so the shock looks the same on every screen.</summary>
        [Networked] public byte ShockId { get; set; }
        /// <summary>How many SHIELDs are stacked (0-3; a layer of its own, next to whatever effect EffectId shows).</summary>
        [Networked] public byte ShieldLayers { get; set; }
        /// <summary>The player's outfit and effect styles (a packed Look): everyone draws them the same.</summary>
        [Networked] public long LookCode { get; set; }
        /// <summary>The second half of the look (slots 16 and up: doors, double jump, second life).</summary>
        [Networked] public long LookCode2 { get; set; }
        /// <summary>Counters of double jumps and second lives: a change makes the ghost play that effect in their style.</summary>
        [Networked] public byte AirJumpId { get; set; }
        [Networked] public byte ReviveId { get; set; }
        /// <summary>The castle: times a pursuer caught them (a change = the big DARK MAGE strike on the ghost), and the
        /// pursuer after them now (0 none, 1 boulder, 2 spirit) with where it is - drawn only while you spectate them.</summary>
        [Networked] public byte CatchId { get; set; }
        [Networked] public byte PursuerKind { get; set; }
        [Networked] public Vector3 PursuerPos { get; set; }
        /// <summary>The player's level (docs/design/XP_PLAN.md) for room cards and name tags; 0 for bots (they show none).</summary>
        [Networked] public int Level { get; set; }
        /// <summary>The player's UGS id (logged-in players; empty for guests and bots): friend requests from the results table.</summary>
        [Networked] public NetworkString<_32> UgsId { get; set; }
        /// <summary>The player's ranked rating (for everyone's rating maths in a ranked match).</summary>
        [Networked] public int Rating { get; set; }
        /// <summary>Tier, last season's badge and crown, packed (Ranked.MyRankInfo / Ranked.Unpack).</summary>
        [Networked] public int RankInfo { get; set; }
        public Ranked.Info Rank { get { return Ranked.Unpack(RankInfo); } }
        byte seenAirJump, seenRevive, seenCatch, seenEffect;
        bool seenInit;
        public Look Look { get { return new Look(LookCode, LookCode2); } }
        /// <summary>Track switches (buttons, crumbling platforms) this player triggered in the current run (ring buffer).</summary>
        [Networked, Capacity(SwitchCapacity)] public NetworkArray<int> Switches => default;
        [Networked] public int SwitchCount { get; set; }
        const int SwitchCapacity = 32;

        [Tooltip("Ghost glow and transparency for other players.")]
        public float ghostGlow = 1.6f;
        [Range(0f, 1f)] public float ghostAlpha = 0.6f;

        public StickmanVisual ghost;
        PursuerView pursuerView;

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
        float trailBehind = -1f;   // how far behind its path the ghost is drawn right now (eases to the target)
        readonly LineRenderer[] shieldRings = new LineRenderer[BoxEffects.MaxShields];
        FreezeProp ghostIce;
        bool heardFinish;
        int lastShields;
        /// <summary>How far behind you (in metres) other players are drawn: base + a bit more per player.
        /// Replaying their real path that far back keeps their jumps on the obstacles.</summary>
        public const float TrailBase = 3f, TrailStep = 0.6f;

        /// <summary>
        /// Other players arrive a little late over the network; we estimate where they really are
        /// (network position + speed x delay), then draw them a short moment behind that.
        /// </summary>
        public Vector3 DisplayPosition
        {
            get
            {
                if (ownsRunner && localRunner != null) return localRunner.transform.position;   // the host's own bot
                return HasStateAuthority || !hasShown ? transform.position + new Vector3(lead, 0f, 0f) : shownPos;
            }
        }
        /// <summary>Where this player really is now (estimated), not where their ghost is drawn behind you.</summary>
        public Vector3 RealPosition
        {
            get { return ownsRunner && localRunner != null ? localRunner.transform.position : transform.position + new Vector3(lead, 0f, 0f); }
        }
        /// <summary>What the camera follows when you watch this player. A host's bot is its own runner here
        /// (smooth physics) - not this object, which only moves once per network tick and made the view judder.</summary>
        public Transform DisplayTransform
        {
            get
            {
                if (ownsRunner && localRunner != null) return localRunner.transform;
                return ghost != null && !HasStateAuthority ? ghost.transform : transform;
            }
        }
        const float MaxLeadSeconds = 0.4f;

        /// <summary>This player's place in the queue behind you (0 = right behind), stable for the match.</summary>
        int TrailSlot()
        {
            int slot = 0;
            foreach (var p in All)
                if (p != null && p != this && !p.HasStateAuthority && p.Object != null && p.Object.IsValid && p.Owner.PlayerId < Owner.PlayerId) slot++;
            return slot;
        }

        public PlayerRef Owner { get { return IsBot ? BotRef(BotId) : Object.StateAuthority; } }
        public string NickText { get { return Nick.ToString(); } }
        public Color PlayerColor { get { return Palette[Mathf.Abs(Owner.PlayerId) % Palette.Length]; } }

        /// <summary>The runner this player's object drives on this machine: your own runner (on your machine)
        /// or a bot's runner (on the host). Null for everyone else - they're ghosts here.</summary>
        public RunnerController OwnRunner { get { return HasStateAuthority ? localRunner : null; } }

        /// <summary>The player whose runner this is (your own, or a host bot's), or null.</summary>
        public static NetPlayer FindByRunner(RunnerController r)
        {
            if (r == null) return null;
            foreach (var np in All) if (np != null && np.localRunner == r && np.HasStateAuthority) return np;
            return null;
        }

        public static NetPlayer Find(PlayerRef player)
        {
            foreach (var p in All) if (p != null && p.Object != null && p.Object.IsValid && p.Owner == player) return p;
            return null;
        }

        public override void Spawned()
        {
            All.Add(this);
            Chandelier.Moved += OnChandelierMoved;
            RosterVersion++;
            if (ghost == null) ghost = GetComponentInChildren<StickmanVisual>(true);

            if (HasStateAuthority && IsBot)
            {
                // the host runs this bot: its own runner on the host's track, driven by a BotBrain;
                // it gets a random outfit, the same on every screen
                var botLook = Cosmetics.Random(new System.Random(BotId * 131 + 7));
                LookCode = botLook.code;
                LookCode2 = botLook.code2;
                MakeBotRunner();
                if (ghost != null) ghost.gameObject.SetActive(false);
                Ready = true;
            }
            else if (HasStateAuthority)
            {
                Local = this;
                Nick = MultiplayerGame.LocalNick;
                LookCode = Cosmetics.Mine.code;
                LookCode2 = Cosmetics.Mine.code2;
                Level = PlayerLevel.Mine;
                UgsId = Friends.MyId;
                Rating = Ranked.Rating;
                RankInfo = Ranked.MyRankInfo;
                // your own runner (FindFirstObjectByType could return a bot's clone of it)
                localRunner = MultiplayerGame.Instance != null ? MultiplayerGame.Instance.runner : FindFirstObjectByType<RunnerController>();
                if (ghost != null) ghost.gameObject.SetActive(false);
            }
            else if (ghost != null)
            {
                ghost.SetColor(PlayerColor, ghostGlow, ghostAlpha);
                ghost.SetSortingOffset(-10);   // your own stickman is always drawn in front
                ghostOutfit = ghost.GetComponent<StickmanOutfit>();
                if (ghostOutfit == null) ghostOutfit = ghost.gameObject.AddComponent<StickmanOutfit>();
                // the marathon SPEED BOOST of another player: everyone sees the big trail
                BoostTrail.On(ghost.transform, () => !Hidden && !Dead && EffectId == (byte)BoxEffect.SpeedBoost
                    && MultiplayerGame.Instance != null && MultiplayerGame.Instance.level != null && MultiplayerGame.Instance.level.IsMarathon);
                ghostOutfit.look = Look;
            }
        }

        EffectBadge badge;
        StickmanOutfit ghostOutfit;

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

        void MakeBotRunner()
        {
            var game = MultiplayerGame.Instance;
            if (game == null || game.runner == null) return;
            var go = Instantiate(game.runner.gameObject, game.SpawnPoint, Quaternion.identity);
            go.name = "NetBot " + NickText;
            localRunner = go.GetComponent<RunnerController>();
            ownsRunner = true;
            localRunner.SwitchTriggered += ReportSwitch;
            localRunner.level = game.level;
            localRunner.isLocalPlayer = false;
            botBrain = go.AddComponent<BotBrain>();
            var rnd = new System.Random(BotId * 7919 + 17);
            // the same bots as a bot match: EASY on a full-track room, a sprint room's bots all alike (no difficulty)
            if (game.RoomSprint || game.RoomMarathon) botBrain.Setup(localRunner, game.level, BotDifficulty.Normal, 1f, rnd.Next());
            else botBrain.Setup(localRunner, game.level, BotDifficulty.Easy, BotMatch.Talent(rnd), rnd.Next());
            var vis = go.GetComponentInChildren<StickmanVisual>();
            if (vis != null) { vis.SetColor(PlayerColor, ghostGlow, ghostAlpha); vis.SetSortingOffset(-10); }
            if (localRunner.Outfit != null) localRunner.Outfit.look = Look;
            // runners pass through each other
            foreach (var other in FindObjectsByType<RunnerController>(FindObjectsSortMode.None))
                if (other != localRunner && other.Collider != null && localRunner.Collider != null)
                    Physics2D.IgnoreCollision(other.Collider, localRunner.Collider, true);
            localRunner.ResetAt(game.SpawnPoint);
            localRunner.SetHidden(true);   // shown when a run starts
        }

        /// <summary>Host: a new run - put the bot at the start of the (already rebuilt) track.</summary>
        public void PrepareBotRun(int runId, Vector3 spawn, float trackStartX, float startDelay)
        {
            if (!HasStateAuthority || !IsBot) return;
            if (localRunner == null) MakeBotRunner();
            if (localRunner == null) return;
            localRunner.ResetAt(spawn, trackStartX);
            localRunner.SetHidden(false);
            if (botBrain != null) botBrain.ResetForRun();
            ResetForRun(runId, false);
            botStartAt = Time.time + startDelay;
            botStarted = false;
        }
        bool botStarted;

        /// <summary>Host: the countdown is over - the bot sets off (a moment after the humans, like in bot match).</summary>
        public void BotGo()
        {
            if (!HasStateAuthority || !IsBot || localRunner == null || botStarted) return;
            if (Time.time < botStartAt) return;
            botStarted = true;
            localRunner.StartRunning();
        }

        /// <summary>Host: hide the bot between matches.</summary>
        public void BotToLobby()
        {
            if (!HasStateAuthority || !IsBot || localRunner == null) return;
            localRunner.ResetAt(MultiplayerGame.Instance != null ? MultiplayerGame.Instance.SpawnPoint : Vector3.zero);
            localRunner.SetHidden(true);
            ResetForRun(0, false);
            Ready = true;
        }

        /// <summary>Host: the run is over - a bot still standing stops where it is, like a human does.</summary>
        public void FreezeBot()
        {
            if (!HasStateAuthority || !IsBot || localRunner == null) return;
            if (localRunner.IsRunning && !localRunner.IsDead) localRunner.Freeze();
        }

        // set when this object made its own bot runner; read in Despawned, where networked
        // state (BotId) may already be gone
        bool ownsRunner;

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            Chandelier.Moved -= OnChandelierMoved;
            if (localRunner != null && ownsRunner) Destroy(localRunner.gameObject);
            if (badge != null) Destroy(badge.gameObject);
            All.Remove(this);
            RosterVersion++;
            if (Local == this) Local = null;
        }

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority) return;
            if (!IsBot && LookCode != Cosmetics.Mine.code) LookCode = Cosmetics.Mine.code;
            if (!IsBot && LookCode2 != Cosmetics.Mine.code2) LookCode2 = Cosmetics.Mine.code2;
            if (!IsBot && Level != PlayerLevel.Mine) Level = PlayerLevel.Mine;   // levels up mid-match
            if (!IsBot && UgsId.ToString() != Friends.MyId) UgsId = Friends.MyId;   // logged in while in the room
            if (!IsBot && Rating != Ranked.Rating && (MatchState.Instance == null || MatchState.Instance.Phase == MatchPhase.Waiting)) Rating = Ranked.Rating;
            if (!IsBot && RankInfo != Ranked.MyRankInfo) RankInfo = Ranked.MyRankInfo;
            if (IsBot && localRunner == null) MakeBotRunner();   // host changed: the new host takes the bot over
            if (localRunner == null) return;
            if (IsBot)
            {
                // the bot reports its own crash / outrun (a human's runner does this through MultiplayerGame)
                if (localRunner.IsDead && !Dead) { Dead = true; DeathDistance = Mathf.Max(0f, localRunner.Distance); }
                var g = MultiplayerGame.Instance;
                if (g != null && g.ChaseTarget >= 0f && localRunner.IsRunning && !localRunner.IsDead && !Outran
                    && localRunner.Distance > g.ChaseTarget + MultiplayerGame.OutrunMargin) { localRunner.Freeze(); Outran = true; }
            }
            transform.position = localRunner.transform.position;
            Running = localRunner.IsRunning;
            Grounded = localRunner.IsGrounded;
            // hanging on a chandelier: not running (other screens draw the ghost a little ahead by its speed - while it
            // swings that pushed it off the rope, flying through the air)
            Speed = localRunner.Hanging != null ? 0f : localRunner.CurrentSpeed;
            Flipped = localRunner.GravityDir < 0f;
            bool live = localRunner.IsRunning && !localRunner.IsDead;
            EffectId = (byte)(live ? localRunner.BadgeEffect : BoxEffect.None);
            ShieldLayers = (byte)(live ? localRunner.ShieldLayers : 0);
            if (localRunner.Finished && FinishTick == 0)
            {
                FinishTick = Runner.Tick;
                // the crossing happened a moment ago on this machine's clock: move it onto the shared network time
                float ago = Mathf.Max(0f, Time.time - localRunner.CrossTime) / Mathf.Max(0.01f, Time.timeScale);
                FinishTime = (float)Runner.SimulationTime - ago;
            }
            EffectLeft = localRunner.BadgeFraction;
            StunId = (byte)localRunner.Stun;
            ShockId = (byte)localRunner.ShockStyle;
            AirJumpId = (byte)localRunner.AirJumps;
            ReviveId = (byte)localRunner.Revives;
            CatchId = (byte)localRunner.Catches;
            PursuerKind = (byte)(live ? localRunner.PursuerKind : 0);
            PursuerPos = localRunner.PursuerPos;
        }

        public override void Render()
        {
            if (HasStateAuthority || ghost == null) return;

            // the one you're watching is shown where they really are: no lead guess, no queue behind you
            var game = MultiplayerGame.Instance;
            bool watched = game != null && game.Watched == this;
            float target = 0f;
            if (Running && !Dead && !Hidden && !watched)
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
            // Drawn where they really are, so a lightning bolt or an ice block lands right on them
            // (they used to be drawn a few metres behind their path).
            float wantBehind = 0f;
            if (trailBehind < 0f) trailBehind = wantBehind;
            float catchUp = Mathf.Max(Speed, 4f) * Time.deltaTime;   // shrinking: at running speed
            float fallBack = Mathf.Max(Speed, 2f) * 0.5f * Time.deltaTime;   // growing again: slower than they run, so it never goes backwards
            trailBehind = trailBehind > wantBehind ? Mathf.MoveTowards(trailBehind, wantBehind, catchUp) : Mathf.MoveTowards(trailBehind, wantBehind, fallBack);
            float behind = trailBehind;
            while (trail.Count > 2 && trail[1].pos.x < trail[trail.Count - 1].pos.x - behind - 1f) trail.RemoveAt(0);
            Sample shown = SampleBehind(behind);
            // a big jump forward in one frame is a TELEPORT: show it in their style
            if (hasShown && !Dead && shown.pos.x - shownPos.x > 6f) TeleportFx.Play(shownPos, shown.pos, Look[CosmeticSlot.Teleport]);
            shownPos = shown.pos;
            hasShown = true;
            ghost.transform.position = shownPos;
            bool wreckReached = Dead && behind <= 0.01f;   // the drawn ghost has reached the crash spot
            // up close (watched) the pose must match the ground you see: judge it from your own copy of the
            // track - the network's grounded flag is newer than the (smoothed) position and runs ahead of it
            if (watched && !shown.flipped && game.level != null)
            {
                float top = game.level.GhostFloorAt(shownPos.x, shownPos.y - 0.92f);   // (the castle: the floor it's on)
                shown.grounded = !float.IsNaN(top) && Mathf.Abs(shownPos.y - 0.92f - top) < 0.15f;
            }

            bool show = !Hidden;
            if (ghost.gameObject.activeSelf != show) ghost.gameObject.SetActive(show);
            ghost.SetState(shown.grounded, Speed, Running || (Dead && !wreckReached));
            ghost.Dancing = Finished && !Running && !Dead;
            ghost.ShockStyle = ShockId;
            ghost.Stun = Dead ? StunKind.None : (StunKind)StunId;
            // GALAXY RUN: everyone rides a hoverboard (flat on it while their SPEED BOOST runs)
            ghost.Board = game.level != null && game.level.IsMarathon
                ? (EffectId == (byte)BoxEffect.SpeedBoost ? StickmanVisual.BoardPose.Prone : StickmanVisual.BoardPose.Riding) : StickmanVisual.BoardPose.None;
            // the marathon: another player fires their SPEED BOOST - the bang and burst on their ghost too
            if (EffectId != seenEffect)
            {
                if (show && EffectId == (byte)BoxEffect.SpeedBoost && game.level != null && game.level.IsMarathon)
                {
                    Explosion.Spawn(ghost.transform.position + Vector3.up * 0.3f, BoxEffects.ColorOf(BoxEffect.SpeedBoost), 3.2f, 0.5f);
                    AudioManager.Play(Sfx.Explosion, 0.45f, 0.9f);
                }
                seenEffect = EffectId;
            }
            if (!seenInit) { seenInit = true; seenAirJump = AirJumpId; seenRevive = ReviveId; seenCatch = CatchId; }
            if (CatchId != seenCatch)
            {
                // caught by their castle pursuer (which only they see): the big DARK MAGE strike, so it isn't "dying of nothing"
                seenCatch = CatchId;
                if (show) LightningFx.Strike(ghost.transform.position, Cosmetics.DarkMage(CosmeticSlot.Lightning), 2f);
            }
            // their pursuer, while you spectate them
            if (pursuerView == null) pursuerView = new PursuerView(transform);
            pursuerView.Show(watched && show && !Dead ? PursuerKind : 0, PursuerPos);
            if (AirJumpId != seenAirJump)
            {
                seenAirJump = AirJumpId;
                if (show) JumpLifeFx.DoubleJump(ghost.transform.position + new Vector3(0f, shown.flipped ? 0.92f : -0.92f, 0f), Look[CosmeticSlot.DoubleJump]);
            }
            if (ReviveId != seenRevive)
            {
                seenRevive = ReviveId;
                if (show) JumpLifeFx.SecondLife(ghost.transform.position, Look[CosmeticSlot.SecondLife]);
            }
            if (Finished && !heardFinish) { heardFinish = true; AudioManager.Play(AudioManager.SetSound(Sfx.Finish, Look), 0.5f); if (show) Particles.Finish(ghost.transform.position); }   // someone crossed the line
            if (!Finished) heardFinish = false;
            var sc = ghost.transform.localScale;
            float wantY = Mathf.Abs(sc.y) * (shown.flipped ? -1f : 1f);
            if (!Mathf.Approximately(sc.y, wantY)) ghost.transform.localScale = new Vector3(sc.x, wantY, sc.z);

            // shields: the same bubbles you see on yourself (one per shield); a pop when one breaks
            int shields = show && !Dead ? ShieldLayers : 0;
            RunnerController.ShowShieldRings(ghost.transform, shieldRings, shields, Look[CosmeticSlot.Shield]);
            if (ghostOutfit != null) { ghostOutfit.look = Look; ghostOutfit.champion = !IsBot && Rank.Champion; }
            if (shields < lastShields && show && !Dead)
                Explosion.Spawn(ghost.transform.position, BoxEffects.ColorOf(BoxEffect.Shield), 1.8f, 0.4f);
            lastShields = shields;

            // frozen: the ice block around the ghost
            bool iceOn = show && !Dead && EffectId == (byte)BoxEffect.Freeze && Speed < 0.1f;
            if (iceOn && ghostIce == null)
            {
                int fs = Look[CosmeticSlot.Freeze];   // stuck in their own FREEZE style
                ghostIce = EffectSkins.MakeFreeze(ghost.transform, fs, 0.8f, 5, 12);
                ghost.Frozen = EffectSkins.PoseFor(fs);
            }
            // last second: the crack (or the shaking) shows on theirs too
            if (iceOn && ghostIce != null && EffectLeft < 0.25f) ghostIce.Crack(0.9f, 13);
            if (!iceOn && ghostIce != null)
            {
                // it broke: shards / a flash where they stood (only when the effect ended, not when they died)
                if (!Dead && EffectId != (byte)BoxEffect.Freeze) ghostIce.Burst(MultiplayerGame.Instance != null ? MultiplayerGame.Instance.level : null);
                Destroy(ghostIce.gameObject); ghostIce = null;
                ghost.Frozen = StickmanVisual.FrozenPose.None;
            }

            // the box effect this player has right now, over its head
            bool badgeOn = show && !Dead && Running && EffectId != 0;
            if (badgeOn && badge == null) badge = EffectBadge.Create(ghost.transform);
            if (badge != null)
            {
                var e = (BoxEffect)EffectId;
                var lv = MultiplayerGame.Instance != null ? MultiplayerGame.Instance.level : null;
                bool straight = lv != null && lv.OnStraight(lv.DistanceOf(RealPosition.x));
                badge.Show(badgeOn ? e : BoxEffect.None, EffectLeft, Flipped, BoxEffects.Seconds(e, straight));
            }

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
            ShieldLayers = 0;
            FinishTick = 0;
            FinishTime = 0f;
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

        // ---------- sprint boxes: everyone sees the strikes and the soap ----------

        /// <summary>LIGHTNING struck this player. Runs on every machine: each draws the bolt; the machine that
        /// runs this player's runner stuns it; every machine slows its own runners standing close by.</summary>
        [Rpc(RpcSources.All, RpcTargets.All)]
        public void RPC_Zap(PlayerRef by)
        {
            if (MultiplayerGame.Instance != null) MultiplayerGame.Instance.OnZapped(this, by);
        }

        // ---------- the match's fastest run: its owner sends the ghost to everyone (SprintGhost) ----------

        /// <summary>A ghost is on its way to `target` alone: its track kind, map, time, sample step, outfit and how many pieces.</summary>
        [Rpc]
        public void RPC_GhostHeader([RpcTarget] PlayerRef target, int kind, int map, float time, float step, long look, long look2, int parts)
        {
            SprintGhost.OnHeader(Owner, kind, map, time, step, look, look2, parts);
        }

        /// <summary>One piece of a ghost (base64, SprintGhost.PartChars long) for `target` alone.</summary>
        [Rpc]
        public void RPC_GhostPart([RpcTarget] PlayerRef target, int map, float time, int index, string data)
        {
            SprintGhost.OnPart(Owner, map, time, index, data);
        }

        /// <summary>A rival's ICE STORM (third FREEZE on the straight) caught this player: the machine running its
        /// runner freezes it.</summary>
        [Rpc(RpcSources.All, RpcTargets.All)]
        public void RPC_IceStorm(PlayerRef by)
        {
            if (MultiplayerGame.Instance != null) MultiplayerGame.Instance.OnIceStorm(this);
        }

        /// <summary>This player dropped PINK SOAP at a track distance: every machine puts a copy there.</summary>
        [Rpc(RpcSources.All, RpcTargets.All)]
        public void RPC_DropSoap(float distance, int id)
        {
            if (MultiplayerGame.Instance == null) return;
            Vector3 from = OwnRunner != null ? OwnRunner.transform.position : DisplayPosition;   // where the thrower is on this screen
            Soap.Spawn(MultiplayerGame.Instance.level, distance, id, OwnRunner, from, Look[CosmeticSlot.Soap]);
        }

        /// <summary>Someone stepped on the soap with this id: it's gone everywhere.</summary>
        /// <summary>Our runner (or the host's bot) grabbed / swings / let go of a castle chandelier: everyone's copy of
        /// it takes over that swing (one chandelier for all).</summary>
        void OnChandelierMoved(RunnerController r, Chandelier ch, bool hanging)
        {
            if (!HasStateAuthority || r == null || r != localRunner || ch == null) return;
            RPC_Chandelier(ch.Id, ch.theta, ch.omega, hanging);
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.Proxies)]
        public void RPC_Chandelier(int id, float theta, float omega, bool hanging)
        {
            foreach (var ch in Chandelier.All)
                if (ch != null && ch.Id == id) { ch.Remote(theta, omega, hanging, ghost != null ? ghost.transform : null); break; }
        }

        [Rpc(RpcSources.All, RpcTargets.All)]
        public void RPC_SoapUsed(int id)
        {
            Soap.Remove(id);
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
