using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// Builds the track ahead of the runner from a seed and removes what is behind.
    /// Same seed = same track for every player. Speed and difficulty depend only on distance,
    /// so the track is identical no matter who runs it.
    /// </summary>
    public partial class LevelGenerator : MonoBehaviour
    {
        [Tooltip("Build a track as soon as the scene starts (off in multiplayer, where the match decides).")]
        public bool generateOnStart = true;

        [Header("Seed")]
        [Tooltip("0 = new random track every run. In multiplayer all players will share one seed.")]
        public int seed = 0;

        [Header("Speed (depends on distance)")]
        public float startSpeed = 7f;
        public float maxSpeed = 14f;
        [Tooltip("How much speed is added every 100 m.")]
        public float speedGainPer100m = 1f;

        [Header("Difficulty")]
        [Tooltip("Distance in meters at which obstacles reach full difficulty.")]
        public float fullDifficultyDistance = 600f;
        [Tooltip("Obstacle-free distance at the start.")]
        public float safeStartLength = 16f;

        [Header("Track")]
        public RunnerController runner;
        public float baseGroundY = -3f;
        [Tooltip("Lowest and highest ground level, relative to the base ground.")]
        public float minLevel = -1f;
        public float maxLevel = 3f;
        public float buildAhead = 45f;
        public float cleanupBehind = 25f;

        [Header("Look")]
        public Color groundLine = new Color(0.45f, 0.35f, 1f);
        public float groundGlow = 1.6f;
        public Color groundFill = new Color(0.07f, 0.07f, 0.12f);
        public Color hazardColor = new Color(1f, 0.24f, 0.66f);
        public float hazardGlow = 2.6f;
        public Color movingColor = new Color(1f, 0.82f, 0.24f);
        public float movingGlow = 1.8f;
        public Color crumbleColor = new Color(1f, 0.55f, 0.2f);
        public float crumbleGlow = 2f;
        public Color padColor = new Color(0.55f, 1f, 0.3f);
        public float padGlow = 2.4f;
        public Color orbColor = new Color(1f, 0.85f, 0.25f);
        public Color speedColor = new Color(0.13f, 0.9f, 1f);
        public Color windColor = new Color(0.6f, 0.85f, 1f);
        public Color gravityColor = new Color(0.7f, 0.45f, 1f);
        public Color doorButtonColor = new Color(0.4f, 1f, 0.45f);
        public float lineWidth = 0.08f;

        /// <summary>Normal: obstacles, then the flat home straight. Sprint: the flat straight only, from the start
        /// (a game mode of its own, and the tie-break run of a match).</summary>
        public enum TrackKind { Normal = 0, Sprint = 1, Marathon = 2 }

        public const float NormalFinish = 2500f, NormalFlatFrom = 2000f, SprintFinish = 1000f;
        /// <summary>MARATHON 10 KM (developer 2026-12-01): the flat straight, 10 km, a box every MarathonBoxSpacing m,
        /// no speed-up with distance (only STAMINA boxes and the one SPEED BOOST make you faster).</summary>
        public const float MarathonFinish = 10000f, MarathonBoxSpacing = 25f, MarathonPace = 19f;   // pace tuned so a run taking every box lasts ~3 min (a jump keeps your full speed)
        public bool IsMarathon { get { return Kind == TrackKind.Marathon; } }
        const float MarathonBuildAhead = 400f;
        const float AfterFinish = 60f;

        public TrackKind Kind { get; private set; }
        /// <summary>The run ends here: whoever crosses first wins the run.</summary>
        public float FinishDistance { get { return Kind == TrackKind.Sprint ? SprintFinish : Kind == TrackKind.Marathon ? MarathonFinish : NormalFinish; } }
        /// <summary>From here to the finish the track is flat, with a box every 25 m.</summary>
        public float FlatFromDistance { get { return Kind == TrackKind.Normal ? NormalFlatFrom : 0f; } }
        /// <summary>No TELEPORT from boxes this close to the finish.</summary>
        public float NoTeleportFrom { get { return FinishDistance - 100f; } }
        /// <summary>Is this distance on the flat straight (where boxes are the whole game)?</summary>
        public bool OnStraight(float distance) { return distance >= FlatFromDistance; }

        public int CurrentSeed { get; private set; }
        public float KillY { get { return baseGroundY + minLevel - 7f; } }
        /// <summary>Upside-down runners die above this.</summary>
        public float KillTopY { get { return baseGroundY + maxLevel + 16f + (castle ? CastleLaneGap * 2f : 0f) + (castleNew ? 14f : 0f); } }   // (the library tower climbs higher)

        /// <summary>A built object. x is where it was built: moving pieces (saws, platforms) drift away
        /// from it over time, and each player builds a section at a different moment, so placement
        /// checks must use x, never the live position, or the tracks would differ between players.</summary>
        struct Piece { public GameObject go; public float x, endX; }
        readonly List<Piece> pieces = new List<Piece>();
        System.Random rng;
        float cursorX;
        float level;
        float startX;

        float GroundTop { get { return baseGroundY + level; } }
        int switchId;

        // =====================================================================
        // Bot hints: what a perfect runner does on this track (press where / how long),
        // and zones where jumping is a mistake. Bots read these and add their own errors.
        // =====================================================================
        public enum HintKind { Press, Avoid, AvoidTap }

        public class BotHint
        {
            public HintKind kind;
            public float x;          // Press: runner centre x where to press. Avoid: zone start
            public float x2;         // Avoid: zone end
            public float hold;       // seconds the button stays down
            public bool lowHop;      // a short hop is required (a long hold is the mistake)
            public bool inAir;       // pressed in mid-air on purpose (jump orb)
            public System.Func<float> dynamicHold;   // computed when pressing (moving platforms)
            // a mystery box near this jump: press at boxX / hold boxHold instead to grab it (riskier)
            public MysteryBox box;
            public float boxX, boxHold;
            /// <summary>Not needed to survive: a jump that only grabs a box floating over plain ground.</summary>
            public bool optional;
            /// <summary>DARK MAGE CASTLE: only for a runner whose centre is in this height band (the floor it is on).</summary>
            public float bandLo = float.NegativeInfinity, bandHi = float.PositiveInfinity;
            /// <summary>DARK MAGE CASTLE: one way of a choice (a path, a door, a mirror): the bot follows the hints of
            /// the option it picked for the group (0 = not part of a choice).</summary>
            public int group, option;
            public bool InBand(float y) { return y >= bandLo && y < bandHi; }
            /// <summary>SPARTA: a wide phalanx gap - press while the shields rise (a PHALANX PUSH), at the latest at this x
            /// (NaN = an ordinary press).</summary>
            public float pushUntilX = float.NaN;
        }

        /// <summary>A choice on the track: how many options, and which one the tell points to (0 = all equal).</summary>
        public class Choice { public int options; public int right; /** the option that goes up / down a floor (chases) */ public int upOption, downOption; }
        public readonly Dictionary<int, Choice> Choices = new Dictionary<int, Choice>();

        public readonly List<BotHint> Hints = new List<BotHint>();

        void AddHint(BotHint h)
        {
            if (castle) CastleTagHint(h);   // the floor it belongs to, and the choice it is part of
            int i = Hints.Count;
            while (i > 0 && Hints[i - 1].x > h.x) i--;
            Hints.Insert(i, h);
        }

        void HintPress(float x, float hold, bool lowHop = false) { AddHint(new BotHint { kind = HintKind.Press, x = x, x2 = x, hold = hold, lowHop = lowHop }); }
        void HintAvoid(float x, float x2) { AddHint(new BotHint { kind = HintKind.Avoid, x = x, x2 = x2 }); }
        void HintAvoidTap(float x) { AddHint(new BotHint { kind = HintKind.AvoidTap, x = x, x2 = x }); }

        // --- fairness: room to land before the next obstacle ---
        float pendingDrop;      // how far the runner drops when leaving the last section (wind block, etc.)
        float pendingOffset;    // extra room needed after the last section (long landing jump)
        float lastRunLevel;     // level of the previous ground run

        public float SpeedAt(float distance)
        {
            if (Kind == TrackKind.Marathon) return MarathonPace;   // the marathon: the same pace all the way (boxes make you faster)
            return Mathf.Min(maxSpeed, startSpeed + Mathf.Max(0f, distance) * speedGainPer100m / 100f);
        }

        /// <summary>Distance from the start of the track at world x.</summary>
        public float DistanceOf(float x) { return x - startX; }
        public float XOf(float distance) { return startX + distance; }

        public float DifficultyAt(float distance)
        {
            return Mathf.Clamp01(distance / Mathf.Max(1f, fullDifficultyDistance));
        }

        bool built;

        void Start()
        {
            if (generateOnStart) ResetTrack(seed);
        }

        /// <summary>Removes the old track and builds a new one from this seed (0 = random).</summary>
        /// <summary>Removes the old track and builds a new one from this seed (0 = random). `practice`: solo practice
        /// (the castle is then the "more action" castle, LevelGenerator.CastleAction.cs).</summary>
        public void ResetTrack(int newSeed, TrackKind kind, int map, bool practice)
        {
            castleActionWanted = practice;
            ResetTrack(newSeed, kind, map);
        }
        bool castleActionWanted;

        public void ResetTrack(int newSeed, TrackKind kind = TrackKind.Normal, int map = 0)
        {
            Kind = kind;
            // the map only changes the look (Maps): the castle hall around a DARK MAGE CASTLE sprint
            Maps.ActiveSprint = kind != TrackKind.Normal;   // the marathon uses the sprint maps' looks
            Maps.Active = map;
            castle = Maps.CastleFullActive;   // the castle 2.5 km builds its own track (LevelGenerator.Castle.cs)
            castleAction = castle && (CastleActionInPractice || CastleActionEverywhere);   // the "more action" castle is THE castle now (tests can switch it off)
            castleNew = castleAction;   // the newest castle ideas: everywhere now - practice, bot match, online (developer, 2026-11-04)
            castleActionWanted = false;
            CastleDecor.For(this).Set(Maps.CastleSprintActive || castle, castle);
            sparta = Maps.SpartaFullActive;   // SPARTA 2.5 km builds its own track (LevelGenerator.Sparta.cs)
            spartaLook = Maps.SpartaActive;   // the road, the pass behind it, the SPARTA finish (both modes)
            SpartaDecor.For(this).Set(spartaLook);
            galaxyLook = Maps.GalaxyActive;   // GALAXY RUN: space, no ground to see (the board flies)
            GalaxyDecor.For(this).Set(galaxyLook);
            TrackSkins.ApplyTheme(this);   // your OBSTACLES theme and BOXES style (only on your screen)
            foreach (var p in pieces) if (p.go != null) Destroy(p.go);
            pieces.Clear();
            IceShards.ClearAll();
            Soap.ClearAll();
            hasRange = false;
            switchId = 0;
            Hints.Clear();
            Choices.Clear();
            sections.Clear();
            nextBoxAt = boxFromDistance;
            marathonBoxes = 0;
            pendingDrop = 0f;
            pendingOffset = 0f;
            lastRunLevel = 0f;

            CurrentSeed = newSeed != 0 ? newSeed : Random.Range(1, int.MaxValue);
            rng = new System.Random(CurrentSeed);
            // from the start of the track, not the runner's own place in the start line - so every machine
            // builds the track at the same x
            startX = runner != null ? runner.TrackStartX : 0f;
            cursorX = startX - 15f;
            level = 0f;
            // flat ground for the whole start line too (up to 15 runners, StartLineGap apart), then the safe start
            float line = kind == TrackKind.Normal ? (Net.MatchState.MaxPlayers - 1) * Net.MultiplayerGame.StartLineGap : 0f;
            BuildRun(safeStartLength + 15f + line, false);
            GalaxyStarter.Build(transform, startX, baseGroundY, galaxyLook);   // GALAXY RUN: the astronaut's station over the start
            ResetCastle();
            ResetSparta();
            built = true;
        }

        // Multiplayer: x range covered by everyone still running, so the track exists
        // around other players too (spectating after a crash, slower players behind you).
        bool hasRange;
        float rangeMin, rangeMax;

        /// <summary>Keep / build the track for this whole x range (min = last runner, max = leader).</summary>
        public void SetInterestRange(float minX, float maxX)
        {
            hasRange = true;
            rangeMin = Mathf.Min(minX, maxX);
            rangeMax = Mathf.Max(minX, maxX);
        }

        public void ClearInterestRange() { hasRange = false; }

        void Update()
        {
            if (runner == null || !built) return;
            float rx = runner.transform.position.x;
            float lo = hasRange ? rangeMin : rx;
            float hi = hasRange ? rangeMax : rx;
            // Never remove the ground under our own runner while it's in the run - whatever the
            // others are doing (a stale far-away position used to delete the track and kill you).
            if (!runner.IsDead && !runner.IsHidden) { lo = Mathf.Min(lo, rx); hi = Mathf.Max(hi, rx); }

            // MARATHON: a fired boost runs at ~300 m/s - 45 m ahead is gone within a frame (fell / hit the new piece's
            // side), so the flat 10 km is laid well ahead (cheap: plain ground and boxes)
            float ahead = IsMarathon ? MarathonBuildAhead : buildAhead;
            int guard = 0;
            while (cursorX < hi + ahead && guard++ < 40) BuildNext();

            // forget obstacle sections far behind everyone (second life never goes back that far)
            while (sections.Count > 1 && sections[0].end < lo - cleanupBehind - 60f) sections.RemoveAt(0);

            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                if (pieces[i].go == null) { pieces.RemoveAt(i); continue; }
                if (pieces[i].endX < lo - cleanupBehind)
                {
                    Destroy(pieces[i].go);
                    pieces.RemoveAt(i);
                }
            }
        }

        // ---------- helpers ----------

        float R(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }
        bool Chance(float p) { return rng.NextDouble() < p; }
        float Dist(float x) { return x - startX; }
        float ClampLevel(float l) { return Mathf.Clamp(l, minLevel, maxLevel); }

        /// <summary>Horizontal distance of a full jump at this point of the track.</summary>
        float Reach(float x, float drop)
        {
            return SpeedAt(Dist(x)) * runner.JumpAirTime(drop);
        }
    }
}
