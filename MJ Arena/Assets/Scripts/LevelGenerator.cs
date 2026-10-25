using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// Builds the track ahead of the runner from a seed and removes what is behind.
    /// Same seed = same track for every player. Speed and difficulty depend only on distance,
    /// so the track is identical no matter who runs it.
    /// </summary>
    public class LevelGenerator : MonoBehaviour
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

        /// <summary>The run ends here: whoever crosses first wins the run.</summary>
        public const float FinishDistance = 3000f;
        /// <summary>From here to the finish the track is flat (boxes still appear).</summary>
        public const float FlatFromDistance = 2500f;
        /// <summary>No TELEPORT from boxes this close to the finish.</summary>
        public const float NoTeleportFrom = 2900f;
        const float AfterFinish = 60f;

        public int CurrentSeed { get; private set; }
        public float KillY { get { return baseGroundY + minLevel - 7f; } }
        /// <summary>Upside-down runners die above this.</summary>
        public float KillTopY { get { return baseGroundY + maxLevel + 16f; } }

        struct Piece { public GameObject go; public float endX; }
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
        }

        public readonly List<BotHint> Hints = new List<BotHint>();

        void AddHint(BotHint h)
        {
            int i = Hints.Count;
            while (i > 0 && Hints[i - 1].x > h.x) i--;
            Hints.Insert(i, h);
        }

        void HintPress(float x, float hold, bool lowHop = false) { AddHint(new BotHint { kind = HintKind.Press, x = x, x2 = x, hold = hold, lowHop = lowHop }); }
        void HintAvoid(float x, float x2) { AddHint(new BotHint { kind = HintKind.Avoid, x = x, x2 = x2 }); }
        void HintAvoidTap(float x) { AddHint(new BotHint { kind = HintKind.AvoidTap, x = x, x2 = x }); }

        const float FullHold = 0.42f;

        /// <summary>
        /// Simulates a jump (same physics as RunnerController) and returns how far ahead the runner
        /// lands at height landDh (relative to take-off), or -1 if it never gets there.
        /// clears = whether the feet are at least clearH high when passing clearDx (if clearDx > 0).
        /// </summary>
        public float JumpLanding(float hold, float vx, float landDh, float clearDx, float clearH, out bool clears)
        {
            clears = clearDx <= 0f;
            if (runner == null) return -1f;
            float gUp = Mathf.Abs(Physics2D.gravity.y) * runner.gravityScale;
            float gDown = gUp * runner.fallGravityMultiplier;
            float y = 0f, vy = runner.jumpVelocity, t = 0f;
            const float dt = 0.01f;
            bool cut = false, checkedClear = clearDx <= 0f;
            float holdEff = hold + 0.02f;   // the release is seen on the next physics step
            for (int i = 0; i < 400; i++)
            {
                if (!cut && t >= holdEff && vy > 0f) { vy *= runner.jumpCutMultiplier; cut = true; }
                vy -= (vy < 0f ? gDown : gUp) * dt;
                y += vy * dt;
                t += dt;
                float x = vx * t;
                if (!checkedClear && x >= clearDx) { clears = y >= clearH; checkedClear = true; }
                if (vy < 0f && y <= landDh) return x;
            }
            return -1f;
        }

        /// <summary>Feet height (relative to take-off) after moving dx forward; -99 if already landed.</summary>
        public float FeetAt(float hold, float vx, float dx)
        {
            if (runner == null) return -99f;
            float gUp = Mathf.Abs(Physics2D.gravity.y) * runner.gravityScale;
            float gDown = gUp * runner.fallGravityMultiplier;
            float y = 0f, vy = runner.jumpVelocity, t = 0f, holdEff = hold + 0.02f;
            const float dt = 0.01f;
            bool cut = false;
            for (int i = 0; i < 400; i++)
            {
                if (vx * t >= dx) return y;
                if (!cut && t >= holdEff && vy > 0f) { vy *= runner.jumpCutMultiplier; cut = true; }
                vy -= (vy < 0f ? gDown : gUp) * dt;
                y += vy * dt;
                t += dt;
                if (y < -0.01f) return -99f;
            }
            return -99f;
        }

        /// <summary>
        /// Shortest hold that lands at or past landX at height landDh (relative), with the feet at least
        /// landDh + 0.2 high where the landing ground begins (landStart) so we don't clip its edge.
        /// Full jump if nothing works.
        /// </summary>
        public float PlanHold(float v, float takeoffX, float landX, float landDh, float clearX = -1f, float clearH = 0f, float landStart = -1f)
        {
            for (float h = 0f; h < FullHold; h += 0.02f)
            {
                bool clears;
                float d = JumpLanding(h, v, landDh, clearX > 0f ? clearX - takeoffX : -1f, clearH, out clears);
                if (d < 0f || !clears) continue;
                if (takeoffX + d < landX) continue;
                if (landStart > 0f && landDh > -0.3f && FeetAt(h, v, landStart - 0.3f - takeoffX) < landDh + 0.2f) continue;
                return h;
            }
            return FullHold;
        }

        /// <summary>
        /// Plans a jump over an obstacle spanning [x0, x1] that is h high: the shortest jump that keeps the
        /// feet above h (+margin) while the body passes over it. Adds the hint and returns the landing x.
        /// </summary>
        float HintJumpOver(float x0, float x1, float h)
        {
            float v = SpeedAt(Dist(x0));
            const float margin = 0.25f;
            float bestLand = float.MaxValue, bestTake = x0 - 0.3f - v * 0.3f, bestHold = FullHold;
            for (float lead = 0.08f; lead <= 0.36f; lead += 0.04f)
            {
                float takeoff = x0 - 0.3f - v * lead;
                for (float hold = 0f; hold < FullHold + 0.001f; hold += 0.02f)
                {
                    float a = FeetAt(hold, v, (x0 - 0.3f) - takeoff);
                    float b = FeetAt(hold, v, (x1 + 0.3f) - takeoff);
                    if (a < h + margin || b < h + margin) continue;
                    bool c;
                    float land = takeoff + JumpLanding(hold, v, 0f, -1f, 0f, out c);
                    if (land < bestLand) { bestLand = land; bestTake = takeoff; bestHold = hold; }
                    break;   // longer holds of this lead only land further
                }
            }
            HintPress(bestTake, bestHold);
            return bestLand < float.MaxValue ? bestLand : x1 + v * 0.5f;
        }

        // --- fairness: room to land before the next obstacle ---
        float pendingDrop;      // how far the runner drops when leaving the last section (wind block, etc.)
        float pendingOffset;    // extra room needed after the last section (long landing jump)
        float lastRunLevel;     // level of the previous ground run

        public float SpeedAt(float distance)
        {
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
        public void ResetTrack(int newSeed)
        {
            foreach (var p in pieces) if (p.go != null) Destroy(p.go);
            pieces.Clear();
            hasRange = false;
            switchId = 0;
            Hints.Clear();
            sections.Clear();
            nextBoxAt = boxFromDistance;
            pendingDrop = 0f;
            pendingOffset = 0f;
            lastRunLevel = 0f;

            CurrentSeed = newSeed != 0 ? newSeed : Random.Range(1, int.MaxValue);
            rng = new System.Random(CurrentSeed);
            startX = runner != null ? runner.transform.position.x : 0f;
            cursorX = startX - 15f;
            level = 0f;
            BuildRun(safeStartLength + 15f, false);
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

            int guard = 0;
            while (cursorX < hi + buildAhead && guard++ < 40) BuildNext();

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

        // ---------- track sections ----------

        void BuildNext()
        {
            float sectionStart = cursorX;
            if (Dist(cursorX) >= FlatFromDistance)
            {
                // the home straight: flat ground up to the finish line, then a bit more and nothing
                if (Dist(cursorX) >= FinishDistance + AfterFinish) { cursorX += 1000f; return; }   // the track ends here
                float toFinish = XOf(FinishDistance) - cursorX;
                if (toFinish > 0.5f)
                {
                    float len = Mathf.Min(toFinish, 30f);
                    BuildRun(len, false);
                    TryPlaceBox(sectionStart, cursorX);
                    if (XOf(FinishDistance) - cursorX <= 0.5f) MakeFinishLine(XOf(FinishDistance));
                }
                else BuildRun(AfterFinish, false);
                return;
            }
            BuildSection();
            TryPlaceBox(sectionStart, cursorX);
            sections.Add(new Section { start = sectionStart, end = lastObstacleEnd, speed = SpeedAt(Dist(sectionStart)) });
        }

        /// <summary>One obstacle (start .. end) followed by its flat run (end .. next start).</summary>
        struct Section { public float start, end, speed; }
        readonly List<Section> sections = new List<Section>();
        float lastObstacleEnd;

        /// <summary>
        /// Second life: where to come back after dying at deathX - about a second of running before the
        /// obstacle that killed you, on clear flat ground, so it can be done again (a door: before its button).
        /// </summary>
        public bool RespawnSpotFor(float deathX, out Vector3 spot)
        {
            spot = Vector3.zero;
            float v = SpeedAt(Dist(deathX));
            float obstacleStart, floor;
            int idx = -1;
            for (int i = sections.Count - 1; i >= 0; i--) if (sections[i].start <= deathX + 0.5f) { idx = i; break; }
            if (idx >= 0 && deathX <= sections[idx].end + 1f)
            {
                // inside a gadget section (button + door, speed pad + gap, orbs...): back to before the whole thing
                obstacleStart = sections[idx].start;
                floor = idx > 0 ? sections[idx - 1].end + 0.3f : obstacleStart - 40f;
            }
            else
            {
                // on a flat run: walk back to where the clear ground before this obstacle ends
                float x = deathX;
                int guard = 0;
                while (guard++ < 200 && !ClearSpot(x)) x -= 0.25f;         // out of the obstacle
                if (guard >= 200) return false;
                obstacleStart = x + 0.25f;
                floor = obstacleStart - 40f;   // earlier run obstacles are solid, so the walk-back below stops there anyway
            }

            float want = obstacleStart - v * 1f;
            if (floor > want) floor = Mathf.Min(floor, obstacleStart - 0.5f);
            // the clear spot nearest to `want` - a bit further back is fine, closer to the obstacle costs double
            float bestX = float.NaN, bestCost = float.MaxValue;
            for (float dx = 0f; dx <= v * 1.5f; dx += 0.25f)
            {
                float cx = want - dx;
                if (cx < floor) break;
                if (ClearSpot(cx)) { bestX = cx; bestCost = dx; break; }
            }
            for (float cx = want + 0.25f; cx <= obstacleStart - 0.5f; cx += 0.25f)
            {
                float cost = (cx - want) * 2f;
                if (cost >= bestCost) break;
                if (ClearSpot(cx)) { bestX = cx; bestCost = cost; break; }
            }
            if (!float.IsNaN(bestX)) { spot = new Vector3(bestX, GroundTopAt(bestX) + 0.92f, 0f); return true; }
            return false;
        }

        /// <summary>The finish: a tall black-and-white checkered gate with a "FINISH" banner on top.</summary>
        void MakeFinishLine(float x)
        {
            var go = new GameObject("FinishLine");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(x, GroundTop, 0f);
            const float sq = 0.5f, gateH = 8f;
            int cols = 3, rows = Mathf.RoundToInt(gateH / sq);
            var white = new Color(0.95f, 0.95f, 1f, 0.95f);
            var black = new Color(0.03f, 0.03f, 0.06f, 0.95f);
            for (int c = 0; c < cols; c++)
                for (int r = 0; r < rows; r++)
                    NeonDraw.Fill(go.transform, "Check", new Vector2((c - (cols - 1) * 0.5f) * sq, sq * 0.5f + r * sq), new Vector2(sq, sq), (c + r) % 2 == 0 ? white : black, 3);
            var gold = NeonDraw.Hdr(new Color(1f, 0.82f, 0.24f), 2.4f);
            float hw = cols * sq * 0.5f;
            NeonDraw.Line(go.transform, "Frame", gold, 0.08f, true, NeonDraw.RectPoints(new Vector2(0f, gateH * 0.5f), new Vector2(cols * sq, gateH)), 8);
            // poles either side and the banner across the top
            NeonDraw.Line(go.transform, "PoleL", gold, 0.12f, false, new[] { new Vector3(-hw - 0.3f, 0f, 0f), new Vector3(-hw - 0.3f, gateH + 1.6f, 0f) }, 8);
            NeonDraw.Line(go.transform, "PoleR", gold, 0.12f, false, new[] { new Vector3(hw + 0.3f, 0f, 0f), new Vector3(hw + 0.3f, gateH + 1.6f, 0f) }, 8);
            NeonDraw.Fill(go.transform, "Banner", new Vector2(0f, gateH + 1f), new Vector2(cols * sq + 0.6f + 2.4f, 1.1f), new Color(1f, 0.82f, 0.24f, 0.22f), 7);
            NeonDraw.Line(go.transform, "BannerEdge", gold, 0.07f, true, NeonDraw.RectPoints(new Vector2(0f, gateH + 1f), new Vector2(cols * sq + 0.6f + 2.4f, 1.1f)), 8);
            // "FINISH" written with line strokes on the banner
            Letters(go.transform, "FINISH", new Vector2(-1.45f, gateH + 0.72f), 0.42f, 0.56f, gold);
            Track(go, x + 2f);
        }

        /// <summary>Very small block-letter writer (F I N S H and a few more) for signs on the track.</summary>
        static void Letters(Transform parent, string text, Vector2 at, float w, float h, Color c)
        {
            float x = at.x;
            foreach (char ch in text)
            {
                System.Collections.Generic.List<Vector3[]> strokes = new System.Collections.Generic.List<Vector3[]>();
                switch (ch)
                {
                    case 'F': strokes.Add(new[] { new Vector3(0, 0), new Vector3(0, h), new Vector3(w, h) }); strokes.Add(new[] { new Vector3(0, h * 0.5f), new Vector3(w * 0.8f, h * 0.5f) }); break;
                    case 'I': strokes.Add(new[] { new Vector3(w * 0.5f, 0), new Vector3(w * 0.5f, h) }); break;
                    case 'N': strokes.Add(new[] { new Vector3(0, 0), new Vector3(0, h), new Vector3(w, 0), new Vector3(w, h) }); break;
                    case 'S': strokes.Add(new[] { new Vector3(w, h), new Vector3(0, h), new Vector3(0, h * 0.5f), new Vector3(w, h * 0.5f), new Vector3(w, 0), new Vector3(0, 0) }); break;
                    case 'H': strokes.Add(new[] { new Vector3(0, 0), new Vector3(0, h) }); strokes.Add(new[] { new Vector3(w, 0), new Vector3(w, h) }); strokes.Add(new[] { new Vector3(0, h * 0.5f), new Vector3(w, h * 0.5f) }); break;
                }
                foreach (var st in strokes)
                {
                    for (int i = 0; i < st.Length; i++) st[i] += new Vector3(x, at.y, 0f);
                    NeonDraw.Line(parent, "L", c, 0.06f, false, st, 9);
                }
                x += w * (ch == 'I' ? 0.9f : 1.35f);
            }
        }

        /// <summary>Flat ground under cx with nothing solid, dangerous or interactive right around it.</summary>
        bool ClearSpot(float cx)
        {
            float top = GroundTopAt(cx);
            if (float.IsNaN(top)) return false;
            for (float dx = -0.5f; dx <= 1.5f; dx += 0.5f)
            {
                float t2 = GroundTopAt(cx + dx);
                if (float.IsNaN(t2) || Mathf.Abs(t2 - top) > 0.01f) return false;
            }
            return !BlockedAt(new Rect(cx - 0.7f, top + 0.05f, 2.4f, 2.6f));
        }

        void BuildSection()
        {
            float d = DifficultyAt(Dist(cursorX));
            float wGap = 1f, wUp = 0.6f, wDown = 0.5f;
            float wFloat = 0.25f + 0.5f * d, wMove = 0.15f + 0.6f * d;
            float wPad = d > 0.1f ? 0.2f + 0.25f * d : 0f;
            float wOrb = d > 0.15f ? 0.15f + 0.25f * d : 0f;
            float wButton = d > 0.15f ? 0.15f + 0.2f * d : 0f;
            float wSpeed = d > 0.2f ? 0.12f + 0.2f * d : 0f;
            float wWind = d > 0.2f ? 0.12f + 0.2f * d : 0f;
            float wGravity = d > 0.3f ? 0.1f + 0.2f * d : 0f;
            float wLow = d > 0.2f ? 0.15f + 0.25f * d : 0f;
            float roll = R(0f, wGap + wUp + wDown + wFloat + wMove + wPad + wOrb + wButton + wSpeed + wWind + wGravity + wLow);

            if ((roll -= wPad) < 0f) PadWall();
            else if ((roll -= wOrb) < 0f)
            {
                float k = R(0f, 1f);
                if (d > 0.3f && k < 0.5f) OrbChain(k < 0.25f);   // 3 orbs over a huge gap (or the pink-orb trap)
                else if (Chance(0.5f)) OrbGap(); else OrbTrap();
            }
            else if ((roll -= wButton) < 0f) { if (Chance(0.5f)) ButtonDoor(); else ButtonSpikes(); }
            else if ((roll -= wSpeed) < 0f) { if (Chance(0.5f)) SpeedGap(); else SpeedTrap(); }
            else if ((roll -= wWind) < 0f) { if (Chance(0.5f)) WindLift(); else WindTrap(); }
            else if ((roll -= wGravity) < 0f) { if (Chance(0.5f)) GravityCeiling(); else GravityTrap(); }
            else if ((roll -= wLow) < 0f) LowCeiling();
            else if ((roll -= wGap) < 0f) Gap(d);
            else if ((roll -= wUp) < 0f) StepUp(d);
            else if ((roll -= wDown) < 0f) StepDown();
            else if ((roll -= wFloat) < 0f) FloatingPlatforms(d);
            else MovingPlatformGap(d);

            lastObstacleEnd = cursorX;
            float reach = Reach(cursorX, 0f);
            float maxRun = Dist(cursorX) >= 200f ? 1.7f : 2.2f;   // shorter flat runs later on
            float length = Mathf.Max(4f, R(0.9f, maxRun) * reach + Mathf.Lerp(3f, 1f, d));
            BuildRun(length, true);
        }

        void Gap(float d)
        {
            float newLevel = ClampLevel(level + rng.Next(-1, 2));
            float reach = Reach(cursorX, level - newLevel);
            float maxW = reach * Mathf.Lerp(0.45f, 0.7f, d) * (newLevel > level ? 0.8f : 1f);
            float edge = cursorX, dh = newLevel - level, v = SpeedAt(Dist(edge));
            cursorX += R(1.5f, Mathf.Max(1.8f, maxW));
            level = newLevel;
            float takeoff = edge - 0.35f;
            HintPress(takeoff, PlanHold(v, takeoff, cursorX + 1.0f, dh, -1f, 0f, cursorX));
        }

        /// <summary>
        /// Jump pad sections. The pad throws you very high, so you have to read what comes next:
        ///  A) solid wall far too tall to jump -> you MUST use the pad (don't jump);
        ///  B) wall hanging from above with a passage at the bottom -> you MUST jump over the pad,
        ///     otherwise it throws you into the wall face.
        /// </summary>
        void PadWall()
        {
            if (Chance(0.5f)) PadOverWall(); else PadUnderWall();
        }

        const float PadTallWall = 4f;      // A: wall height (normal jump max is ~2.5)
        const float PassageHeight = 2.2f;  // B: gap under the hanging wall (runner is 1.8 tall)
        const float HangTop = 8f;          // B: hanging wall top: above the pad apex (~7 m), but a DOUBLE JUMP at the apex clears it (~9.5 m)

        void PadOverWall()
        {
            float top = GroundTop;
            float speed = SpeedAt(Dist(cursorX));
            float lead = speed * 0.6f + 2f;   // room to land before the pad
            // launch: feet above 4 m from ~0.22 s to ~1.0 s -> reach the wall at 0.35 s, leave it before ~0.95 s
            float toWall = speed * 0.35f;
            float wallW = Mathf.Clamp(Mathf.Min(R(1.2f, 2.5f), speed * 0.6f - 0.6f), 1f, 2.5f);
            float landing = speed * 1.3f + 3f;
            float total = lead + toWall + wallW + landing;
            MakeBox("Ground", cursorX, cursorX + total, top, KillY - 4f, groundLine, groundGlow);
            MakeJumpPad(cursorX + lead, top);
            float wl = cursorX + lead + toWall;
            MakeBox("TallWall", wl, wl + wallW, top + PadTallWall, top, groundLine, groundGlow);
            HintAvoid(cursorX + lead - 3f, wl + wallW);   // just let the pad throw you over
            cursorX += total;
        }

        void PadUnderWall()
        {
            float top = GroundTop;
            float speed = SpeedAt(Dist(cursorX));
            const float lead = 4f, padW = 1.2f;
            // a normal jump over the pad lands before the wall; a launch reaches the wall
            // after ~0.9 s while still ~5 m up -> hits the wall face
            float toWall = padW + speed * 0.85f + 0.5f;
            float wallW = R(1.5f, 3f);
            float after = speed * 0.6f + 2f;
            float total = lead + toWall + wallW + after;
            MakeBox("Ground", cursorX, cursorX + total, top, KillY - 4f, groundLine, groundGlow);
            MakeJumpPad(cursorX + lead, top);
            float wl = cursorX + lead + toWall;
            MakeBox("HangingWall", wl, wl + wallW, top + HangTop, top + PassageHeight, groundLine, groundGlow);
            float padCenter = cursorX + lead + padW * 0.5f;
            HintPress(padCenter - 0.6f - speed * 0.15f, 0.3f);      // hop over the pad
            HintAvoid(padCenter + 0.6f + speed * 0.5f, wl + wallW);  // then stay low under the wall
            cursorX += total;
        }

        // =====================================================================
        // "Use it or avoid it" gadgets. Each looks the same in both variants;
        // what is around it tells you whether to use it.
        // =====================================================================

        const float LowCeilingHeight = 4.4f;   // base of the hanging spikes: any jump except a long-held one fits under
        const float CeilingHeight = 5f;        // gravity sections

        /// <summary>Plain ground from cursorX, length len, at the current level.</summary>
        void Ground(float len)
        {
            MakeBox("Ground", cursorX, cursorX + len, GroundTop, KillY - 4f, groundLine, groundGlow);
        }

        // ---- low ceiling ----

        /// <summary>Spikes below AND above: only a short hop fits through. A full jump hits the ceiling.</summary>
        void LowCeiling()
        {
            float top = GroundTop, v = SpeedAt(Dist(cursorX));
            const int count = 2;
            float sw = count * 0.6f, side = v * 0.6f, lead = 3f;
            float total = lead + side + sw + side + 2f;
            Ground(total);
            float x = cursorX + lead;
            MakeSpikes(x + side, top, count);
            // hanging block (clearly not a platform you can land on) with spikes underneath
            MakeBox("HangingBlock", x, x + side + sw + side, top + 12f, top + LowCeilingHeight, groundLine, groundGlow);
            MakeCeilingSpikes(x, x + side + sw + side, top + LowCeilingHeight, false);
            HintPress(x + side - v * 0.13f, 0f, true);   // short hop only
            cursorX += total;
        }

        // ---- jump orb ----

        /// <summary>Gap too long for one jump: tap on the orb for a second jump.</summary>
        void OrbGap()
        {
            float top = GroundTop, v = SpeedAt(Dist(cursorX));
            const float lead = 4f;
            Ground(lead);
            float edge = cursorX + lead;
            MakeOrb(new Vector2(edge + v * 0.4f, top + 0.9f + 2.2f));
            HintPress(edge - 0.9f, FullHold);
            AddHint(new BotHint { kind = HintKind.Press, x = edge + v * 0.4f - 0.7f, x2 = edge + v * 0.4f - 0.7f, hold = 0.05f, inAir = true });   // tap on the orb
            cursorX = edge + v * 1.0f;   // a single jump reaches ~0.7 v, jump + orb ~1.2 v
        }

        /// <summary>Spikes to jump over, an orb at the top of the jump and spikes above it: don't tap the orb.</summary>
        void OrbTrap()
        {
            float top = GroundTop, v = SpeedAt(Dist(cursorX));
            const int count = 3;
            float lead = v * 0.8f + 2f, sw = count * 0.6f, after = v * 0.8f + 2f;
            Ground(lead + sw + after);
            float sx = cursorX + lead;
            MakeSpikes(sx, top, count);
            float ox = sx + sw * 0.5f;
            MakeOrb(new Vector2(ox, top + 0.9f + 2.2f));
            MakeCeilingSpikes(ox - v * 0.35f - 1f, ox + v * 0.35f + 1f, top + 4.8f);
            HintPress(sx - v * 0.3f, FullHold);
            HintAvoidTap(ox - 0.7f);                   // do NOT tap the orb
            cursorX += lead + sw + after;
        }

        /// <summary>
        /// Huge gap with three orbs in a row: tap each one (a fresh jump every time) to get across.
        /// Trap version: the third orb is PINK and blows you up - two orbs are enough, the ground
        /// comes back under it, so don't tap the last one.
        /// </summary>
        void OrbChain(bool trap)
        {
            float top = GroundTop, v = SpeedAt(Dist(cursorX));
            const float lead = 4f;
            Ground(lead);
            float edge = cursorX + lead;
            float y = top + 0.9f + 2.2f;
            float x1 = edge + v * 0.4f, step = v * 0.66f, x2 = x1 + step, x3 = x2 + step;
            MakeOrb(new Vector2(x1, y));
            MakeOrb(new Vector2(x2, y));
            MakeOrb(new Vector2(x3, y), trap);
            HintPress(edge - 0.9f, FullHold);
            AddHint(new BotHint { kind = HintKind.Press, x = x1 - 0.7f, x2 = x1 - 0.7f, hold = 0.05f, inAir = true });
            AddHint(new BotHint { kind = HintKind.Press, x = x2 - 0.7f, x2 = x2 - 0.7f, hold = 0.05f, inAir = true });
            float landing;
            if (trap)
            {
                HintAvoidTap(x3 - 0.7f);                // do NOT tap the pink one
                cursorX = x2 + v * 0.3f;               // two orbs land you here (one is not enough)
                landing = x2 + v * 0.85f;
            }
            else
            {
                AddHint(new BotHint { kind = HintKind.Press, x = x3 - 0.7f, x2 = x3 - 0.7f, hold = 0.05f, inAir = true });
                cursorX = x3 + v * 0.45f;              // two orbs fall short, three land ~0.4 v past this edge
                landing = x3 + v * 0.85f;
            }
            // the landing ground belongs to this section: flat until well after you touch down
            float len = landing - cursorX + v * 0.6f + 2f;
            Ground(len);
            cursorX += len;
        }

        // ---- buttons ----

        /// <summary>Green button: opens the door ahead. Jump over it and you hit the closed door.</summary>
        void ButtonDoor()
        {
            float top = GroundTop, v = SpeedAt(Dist(cursorX));
            const float bw = 1f, doorW = 0.5f;
            float lead = v * 0.6f + 2f;       // room to land before the button
            float toDoor = bw + v * 0.9f + 1.5f;
            float total = lead + toDoor + doorW + v * 0.5f + 3f;
            Ground(total);
            float bx = cursorX + lead, dx = bx + toDoor;
            var door = MakeBox("Door", dx, dx + doorW, top + 7f, top, doorButtonColor, padGlow);
            MakeButton(bx, top, bw, ButtonSwitch.Kind.OpenDoor, door.transform, door.GetComponent<Collider2D>(), doorButtonColor, dx);
            HintAvoid(bx - 2f, dx);                    // step on the button
            cursorX += total;
        }

        /// <summary>Pink button: raises a long spike strip ahead. Jump over the button.</summary>
        void ButtonSpikes()
        {
            float top = GroundTop, v = SpeedAt(Dist(cursorX));
            const float lead = 3f, bw = 1f;
            float toStrip = bw + v * 0.8f + 1f;
            int count = Mathf.CeilToInt((v * 0.85f + 1.5f) / 0.6f);
            float stripW = count * 0.6f;
            float total = lead + toStrip + stripW + v * 0.5f + 2f;
            Ground(total);
            float bx = cursorX + lead, sx = bx + toStrip;
            var strip = MakeSpikes(sx, top, count);
            MakeButton(bx, top, bw, ButtonSwitch.Kind.RaiseSpikes, strip.transform, strip.GetComponent<Collider2D>(), hazardColor, sx);
            HintPress(bx + bw * 0.5f - 0.5f - v * 0.15f, 0.3f);   // hop over the button
            cursorX += total;
        }

        // ---- speed pad ----

        /// <summary>Gap too long at normal speed: run over the arrows to get the boost first.</summary>
        void SpeedGap()
        {
            float v = SpeedAt(Dist(cursorX));
            const float pw = 1.5f;
            float lead = v * 0.6f + 2f;       // room to land before the arrows
            float runway = v * 1.6f * 0.45f;
            Ground(lead + pw + runway);
            MakeSpeedPad(cursorX + lead, GroundTop, pw);
            HintAvoid(cursorX + lead - 2.5f, cursorX + lead + pw);   // run over the arrows
            cursorX += lead + pw + runway;
            HintPress(cursorX - 0.7f, FullHold);
            cursorX += v * 0.92f;           // normal jump ~0.7 v, boosted ~1.12 v
        }

        /// <summary>Gap, short platform, gap: with the boost a full jump flies past the platform.</summary>
        void SpeedTrap()
        {
            float v = SpeedAt(Dist(cursorX));
            const float lead = 3f, pw = 1.5f;
            float runway = v * 0.75f + 2f;   // room to land after jumping over the pad
            Ground(lead + pw + runway);
            MakeSpeedPad(cursorX + lead, GroundTop, pw);
            HintPress(cursorX + lead + pw * 0.5f - 0.75f - v * 0.12f, 0.15f);   // hop over the arrows
            cursorX += lead + pw + runway;
            HintPress(cursorX - 0.6f, FullHold);
            cursorX += v * 0.45f;           // gap 1
            float plat = v * 0.3f + 1.5f;
            Ground(plat);
            cursorX += plat;
            HintPress(cursorX - 0.6f, FullHold);
            cursorX += v * 0.5f;            // gap 2
        }

        // ---- wind ----

        /// <summary>Wall too tall to jump: jump inside the wind and it carries you up onto it.</summary>
        void WindLift()
        {
            float top = GroundTop, v = SpeedAt(Dist(cursorX));
            const float lead = 3f, wallH = 3.5f;
            float w = v * 0.6f, blockW = R(3f, 5f);
            float total = lead + w + blockW;
            Ground(total);
            float wx = cursorX + lead;
            MakeWind(wx, wx + w, top, 7f);
            MakeBox("WindBlock", wx + w, wx + w + blockW, top + wallH, top, groundLine, groundGlow);
            HintPress(wx - 0.3f, FullHold);            // jump into the wind
            pendingDrop = wallH + 2f;                  // you come down from high up after the block
            cursorX += total;
        }

        /// <summary>Wind under a spike ceiling: don't jump inside it. Spikes after it: jump once you're out.</summary>
        void WindTrap()
        {
            float top = GroundTop, v = SpeedAt(Dist(cursorX));
            const float lead = 3f;
            float w = v * 0.6f, toSpikes = v * 0.7f + 1f;
            float total = lead + w + toSpikes + 1.2f + v * 0.8f + 2f;
            Ground(total);
            float wx = cursorX + lead;
            MakeWind(wx, wx + w, top, 4.6f);
            MakeCeilingSpikes(wx - 0.5f, wx + w + 0.5f, top + 4.6f);
            MakeSpikes(wx + w + toSpikes, top, 2);
            HintAvoid(wx - 0.5f, wx + w);              // no jumping inside the wind
            HintPress(wx + w + toSpikes - v * 0.3f, FullHold);
            cursorX += total;
        }

        // ---- gravity ----

        /// <summary>Long spike floor with a clean ceiling: take the gate and run upside down.</summary>
        void GravityCeiling()
        {
            float top = GroundTop, v = SpeedAt(Dist(cursorX));
            float lead = v * 0.6f + 2f;       // room to land before the gate
            float gx = cursorX + lead;
            float spikesFrom = gx + v * 0.6f;
            int count = Mathf.CeilToInt((v * 1.5f + 3f) / 0.6f);
            float spikesTo = spikesFrom + count * 0.6f;
            float back = spikesTo + 0.5f;              // gate back to normal, hanging from the ceiling
            float ceilEnd = back + 1.5f;
            float total = (back - cursorX) + v * 0.8f + 3f;
            Ground(total);
            MakeGravityGate(gx, top, true);
            MakeSpikes(spikesFrom, top, count);
            MakeBox("Ceiling", gx - 1f, ceilEnd, top + CeilingHeight + 0.6f, top + CeilingHeight, gravityColor, groundGlow);
            MakeGravityGate(back, top + CeilingHeight, false);
            HintAvoid(gx - 2.5f, gx + 1f);             // take the gate
            cursorX += total;
        }

        /// <summary>Spikes on the ceiling above the gate: jump over the gate and stay on the floor.</summary>
        void GravityTrap()
        {
            float top = GroundTop, v = SpeedAt(Dist(cursorX));
            const float lead = 3f;
            float gx = cursorX + lead;
            float len = v * 1.5f + 3f;
            float total = lead + 1f + len + 2f;
            Ground(total);
            MakeGravityGate(gx, top, true);
            MakeBox("Ceiling", gx - 1f, gx + 1f + len, top + CeilingHeight + 0.6f, top + CeilingHeight, gravityColor, groundGlow);
            MakeCeilingSpikes(gx - 0.5f, gx + 1f + len, top + CeilingHeight, false);
            HintPress(gx - v * 0.15f, FullHold);       // jump over the gate
            cursorX += total;
        }

        void StepUp(float d)
        {
            float rise = (d > 0.4f && Chance(0.4f)) ? 1.5f : 1f;
            if (level + rise > maxLevel) { StepDown(); return; }
            level += rise;
            StepUpHint(rise);
        }

        void StepUpHint(float rise)
        {
            float v = SpeedAt(Dist(cursorX));
            float takeoff = cursorX - 0.3f - v * 0.25f;
            HintPress(takeoff, PlanHold(v, takeoff, cursorX + 1.2f, rise, cursorX - 0.3f, rise + 0.1f));
        }

        void StepDown()
        {
            float fall = Chance(0.5f) ? 1f : 2f;
            if (level - fall < minLevel) fall = level - minLevel;
            if (fall < 0.5f) { level += 1f; StepUpHint(1f); return; }
            level -= fall;
        }

        void FloatingPlatforms(float d)
        {
            int count = (d > 0.5f && Chance(0.5f)) ? 2 : 1;
            for (int i = 0; i < count; i++)
            {
                float platLevel = ClampLevel(level + R(-0.5f, 1.5f));
                float reach = Reach(cursorX, level - platLevel);
                float edge = cursorX, fromLevel = level;
                cursorX += R(1.8f, Mathf.Max(2f, reach * 0.55f));
                float vv = SpeedAt(Dist(edge));
                float w = R(2.5f, 4f) + vv * 0.15f;   // wider at high speed so a landing is possible
                {
                    float takeoff = edge - 0.35f;
                    HintPress(takeoff, PlanHold(vv, takeoff, cursorX + w * 0.45f, platLevel - fromLevel, -1f, 0f, cursorX));
                }
                float top = baseGroundY + platLevel;
                bool crumble = d > 0.25f && Chance(0.35f + 0.3f * d);
                var plat = MakeBox(crumble ? "CrumblePlatform" : "FloatingPlatform", cursorX, cursorX + w, top, top - 0.5f,
                    crumble ? crumbleColor : groundLine, crumble ? crumbleGlow : groundGlow);
                if (crumble) plat.AddComponent<CrumblePlatform>().Id = switchId++;
                cursorX += w;
                level = platLevel;
            }
            float finalLevel = ClampLevel(level + rng.Next(-1, 2));
            float r2 = Reach(cursorX, level - finalLevel);
            float lastEdge = cursorX, lastLevel = level;
            cursorX += R(1.8f, Mathf.Max(2f, r2 * 0.55f));
            level = finalLevel;
            {
                float vv = SpeedAt(Dist(lastEdge)), takeoff = lastEdge - 0.35f;
                HintPress(takeoff, PlanHold(vv, takeoff, cursorX + 1.0f, finalLevel - lastLevel, -1f, 0f, cursorX));
            }
        }

        void MovingPlatformGap(float d)
        {
            float reach = Reach(cursorX, 0f);
            float gapStart = cursorX;
            cursorX += R(1.8f, Mathf.Max(2f, reach * 0.45f));
            float w = 3f + SpeedAt(Dist(cursorX)) * 0.2f;   // wider at high speed
            float top = GroundTop;
            var go = MakeBox("MovingPlatform", cursorX, cursorX + w, top, top - 0.5f, movingColor, movingGlow);
            var body = go.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            var mp = go.AddComponent<MovingPlatform>();
            mp.Init(go.transform.position, new Vector2(0f, Mathf.Lerp(0.8f, 1.5f, d)), R(2.2f, 3.2f), R(0f, 1f));
            float px = cursorX;
            cursorX += w;
            float platEnd = cursorX;
            cursorX += R(1.8f, Mathf.Max(2f, reach * 0.4f));
            float nextStart = cursorX, v = SpeedAt(Dist(px));
            AddMovingHints(mp, top, gapStart, px, platEnd, nextStart, v, w);
            pendingOffset = v * 0.5f;   // the full jump off the platform lands further in
        }

        /// <summary>Two jumps: onto the moving platform (aimed at the height it will have) and off it.</summary>
        void AddMovingHints(MovingPlatform mp, float groundTop, float gapStart, float px, float platEnd, float nextStart, float v, float w)
        {
            float takeoffA = gapStart - 0.35f;
            var hA = new BotHint { kind = HintKind.Press, x = takeoffA, x2 = takeoffA, hold = FullHold };
            hA.dynamicHold = () =>
            {
                float tArrive = (px + w * 0.5f - takeoffA) / Mathf.Max(1f, v);
                float tEdge = (px - takeoffA) / Mathf.Max(1f, v);
                float platTop = mp.PositionAt(RunClock.Now + tArrive).y + 0.25f;
                float edgeTop = mp.PositionAt(RunClock.Now + tEdge).y + 0.25f;
                // land around the middle, and be above the platform's edge when we reach it
                return PlanHold(v, takeoffA, px + w * 0.4f, platTop - groundTop, px - 0.3f, edgeTop - groundTop + 0.3f);
            };
            AddHint(hA);
            float takeoffB = platEnd - 0.35f;
            AddHint(new BotHint { kind = HintKind.Press, x = takeoffB, x2 = takeoffB, hold = FullHold });   // off it: full jump
        }


        void BuildRun(float length, bool decorate)
        {
            float left = cursorX, right = cursorX + length, top = GroundTop;
            MakeBox("Ground", left, right, top, KillY - 4f, groundLine, groundGlow);
            if (decorate) Decorate(left, right, top);
            cursorX = right;
            lastRunLevel = level;
        }

        void Decorate(float left, float right, float top)
        {
            float d = DifficultyAt(Dist(left));
            bool busy = Dist(left) >= 200f;   // from 200 m on: no empty flat stretches
            if (!busy && Chance(Mathf.Lerp(0.45f, 0.1f, d))) return; // calm stretch

            float reach = Reach(left, 0f);
            float x = left + Mathf.Max(3f, reach * 0.6f);
            // landing from higher up takes longer: keep the first obstacle further away
            float drop = Mathf.Max(pendingDrop, lastRunLevel - level);
            if (drop > 0.1f) x += SpeedAt(Dist(left)) * (Mathf.Sqrt(2f * drop / 48f) + 0.2f);
            x += pendingOffset;
            pendingDrop = 0f;
            pendingOffset = 0f;
            int guard = 0;
            while (guard++ < 6)
            {
                float used = PlaceObstacle(x, right, top, d, reach);
                if (used <= 0f && busy && x + 0.6f + reach * 0.7f <= right)
                {
                    MakeSpikes(x, top, 1);   // the picked obstacle didn't fit: still put something here
                    HintJumpOver(x, x + 0.6f, 0.45f);
                    used = 0.6f;
                }
                if (used <= 0f) break;
                x += used + reach * 0.9f + R(1f, 3f) * (1f - d) + 0.5f;
            }
        }

        /// <summary>Places one obstacle starting at x. Returns its width, or 0 if it does not fit.</summary>
        float PlaceObstacle(float x, float right, float top, float d, float reach)
        {
            float wSpikes = 1f, wBlock = 0.7f, wLowSaw = 0.3f + 0.5f * d, wHighSaw = d > 0.25f ? 0.5f * d : 0f;
            float wSpikedBlock = d > 0.15f ? 0.25f + 0.35f * d : 0f;
            float wPatrolSaw = d > 0.3f ? 0.2f + 0.4f * d : 0f;
            float roll = R(0f, wSpikes + wBlock + wLowSaw + wHighSaw + wSpikedBlock + wPatrolSaw);

            if ((roll -= wSpikedBlock) < 0f)
            {
                // block with spikes on top: jump over it completely
                int count = 2 + (Chance(0.4f) ? 1 : 0);
                float w = count * 0.6f;
                if (x + w + reach * 0.8f > right) return 0f;
                MakeBox("SpikedBlock", x, x + w, top + 0.9f, top, groundLine, groundGlow);
                MakeSpikes(x, top + 0.9f, count);
                HintJumpOver(x, x + w, 1.35f);
                return w;
            }
            if ((roll -= wPatrolSaw) < 0f)
            {
                // ground saw rolling back and forth: jump over it
                const float r = 0.5f;
                float amp = R(0.8f, 1.4f);
                float w = 2f * (amp + r);
                if (x + w + reach * 0.8f > right) return 0f;
                MakePatrolSaw(new Vector2(x + amp + r, top + r * 0.8f), r, amp);
                HintPress(x - SpeedAt(Dist(x)) * 0.15f, FullHold);
                return w;
            }

            if ((roll -= wSpikes) < 0f)
            {
                int count = 1 + rng.Next(0, 1 + (int)(d * 3f));
                float w = count * 0.6f;
                if (x + w + reach * 0.8f > right) return 0f;
                MakeSpikes(x, top, count);
                HintJumpOver(x, x + w, 0.45f);
                return w;
            }
            if ((roll -= wBlock) < 0f)
            {
                float w = R(1.5f, 3f);
                float h = (d > 0.5f && Chance(0.4f)) ? 1.5f : 1f;
                if (x + w + reach * 0.8f > right) return 0f;
                MakeBox("Block", x, x + w, top + h, top, groundLine, groundGlow);
                HintJumpOver(x, x + w, h);
                return w;
            }
            if ((roll -= wLowSaw) < 0f)
            {
                const float r = 0.5f;
                if (x + 2f * r + reach * 0.8f > right) return 0f;
                MakeSaw(new Vector2(x + r, top + r * 0.8f), r, 0f);
                HintJumpOver(x, x + 2f * r, r * 1.8f);
                return 2f * r;
            }
            {
                // High saw: walk under it, do not jump.
                const float r = 0.55f;
                if (x + 2f * r + reach * 0.8f > right) return 0f;
                float bob = (d > 0.6f && Chance(0.5f)) ? 0.5f : 0f;
                MakeSaw(new Vector2(x + r, top + 2.25f + r), r, bob);
                HintAvoid(x - SpeedAt(Dist(x)) * 0.6f, x + 2f * r);   // walk under it
                return 2f * r;
            }
        }

        // ---------- builders ----------

        void Track(GameObject go, float endX)
        {
            pieces.Add(new Piece { go = go, endX = endX });
        }

        GameObject MakeBox(string name, float left, float right, float top, float bottom, Color line, float glow)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            float w = right - left, h = top - bottom;
            go.transform.position = new Vector3(left + w * 0.5f, bottom + h * 0.5f, 0f);
            var col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(w, h);
            NeonDraw.Fill(go.transform, "Fill", Vector2.zero, new Vector2(w, h), groundFill, 0);
            NeonDraw.Line(go.transform, "Outline", NeonDraw.Hdr(line, glow), lineWidth, true, NeonDraw.RectPoints(Vector2.zero, new Vector2(w, h)), 5);
            Track(go, right);
            return go;
        }

        GameObject MakeSpikes(float left, float top, int count)
        {
            const float sw = 0.6f, sh = 0.7f;
            var go = new GameObject("Spikes");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(left, top, 0f);

            var pts = new Vector3[count * 2 + 1];
            for (int i = 0; i < pts.Length; i++) pts[i] = new Vector3(i * sw * 0.5f, (i % 2 == 1) ? sh : 0f);
            NeonDraw.Line(go.transform, "Spikes", NeonDraw.Hdr(hazardColor, hazardGlow), lineWidth, false, pts, 6);

            float w = count * sw;
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(Mathf.Max(0.2f, w - 0.25f), sh * 0.6f);
            col.offset = new Vector2(w * 0.5f, sh * 0.3f);
            go.AddComponent<Hazard>();
            Track(go, left + w);
            return go;
        }

        /// <summary>Spikes hanging down from a ceiling slab (bottom of the spikes' base at baseY).</summary>
        void MakeCeilingSpikes(float left, float right, float baseY, bool withSlab = true)
        {
            const float sw = 0.6f, sh = 0.7f;
            int count = Mathf.Max(1, Mathf.FloorToInt((right - left) / sw));
            float w = count * sw;
            if (withSlab) MakeBox("CeilingSlab", left, left + w, baseY + 0.8f, baseY, groundLine, groundGlow);
            var go = new GameObject("CeilingSpikes");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(left, baseY, 0f);
            var pts = new Vector3[count * 2 + 1];
            for (int i = 0; i < pts.Length; i++) pts[i] = new Vector3(i * sw * 0.5f, (i % 2 == 1) ? -sh : 0f);
            NeonDraw.Line(go.transform, "Spikes", NeonDraw.Hdr(hazardColor, hazardGlow), lineWidth, false, pts, 6);
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(Mathf.Max(0.2f, w - 0.25f), sh * 0.6f);
            col.offset = new Vector2(w * 0.5f, -sh * 0.3f);
            go.AddComponent<Hazard>();
            Track(go, left + w);
        }

        void MakeOrb(Vector2 center, bool explosive = false)
        {
            var go = new GameObject(explosive ? "PinkOrb" : "JumpOrb");
            go.transform.SetParent(transform, false);
            go.transform.position = center;
            var ring = new GameObject("Ring");
            ring.transform.SetParent(go.transform, false);
            Color c = NeonDraw.Hdr(explosive ? hazardColor : orbColor, explosive ? hazardGlow : padGlow);
            NeonDraw.Line(ring.transform, "Outer", c, lineWidth, true, NeonDraw.CirclePoints(Vector2.zero, 0.45f, 18), 7);
            NeonDraw.Line(ring.transform, "Inner", c, lineWidth * 0.7f, true, NeonDraw.CirclePoints(Vector2.zero, 0.22f, 4), 7);
            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 1.1f;
            go.AddComponent<JumpOrb>().explosive = explosive;
            Track(go, center.x + 1f);
        }

        void MakeButton(float left, float top, float w, ButtonSwitch.Kind kind, Transform target, Collider2D targetCol, Color color, float targetX)
        {
            var go = new GameObject(kind == ButtonSwitch.Kind.OpenDoor ? "DoorButton" : "SpikeButton");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(left + w * 0.5f, top, 0f);
            Color c = NeonDraw.Hdr(color, padGlow);
            NeonDraw.Line(go.transform, "Base", c, lineWidth, false, new[] { new Vector3(-w * 0.5f, 0.02f), new Vector3(w * 0.5f, 0.02f) }, 6);
            var cap = new GameObject("Cap");
            cap.transform.SetParent(go.transform, false);
            NeonDraw.Fill(cap.transform, "Fill", new Vector2(0f, 0.12f), new Vector2(w * 0.7f, 0.2f), groundFill, 1);
            NeonDraw.Line(cap.transform, "Outline", c, lineWidth, true, NeonDraw.RectPoints(new Vector2(0f, 0.12f), new Vector2(w * 0.7f, 0.2f)), 6);
            // thin line on the ground showing what the button is connected to
            NeonDraw.Line(go.transform, "Link", NeonDraw.Hdr(color, 0.7f, 0.45f), lineWidth * 0.5f, false,
                new[] { new Vector3(w * 0.5f, 0.06f), new Vector3(targetX - (left + w * 0.5f), 0.06f) }, 3);
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(w * 0.8f, 0.3f);
            col.offset = new Vector2(0f, 0.15f);
            var sw = go.AddComponent<ButtonSwitch>();
            sw.Id = switchId++;
            sw.kind = kind;
            sw.cap = cap.transform;
            sw.target = target;
            sw.targetCollider = targetCol;
            sw.Setup();
            Track(go, Mathf.Max(left + w, targetX + 1f));
        }

        void MakeSpeedPad(float left, float top, float w)
        {
            var go = new GameObject("SpeedPad");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(left + w * 0.5f, top, 0f);
            Color c = NeonDraw.Hdr(speedColor, padGlow);
            NeonDraw.Line(go.transform, "Base", c, lineWidth, false, new[] { new Vector3(-w * 0.5f, 0.03f), new Vector3(w * 0.5f, 0.03f) }, 6);
            var arrows = new GameObject("Arrows");
            arrows.transform.SetParent(go.transform, false);
            for (int i = 0; i < 3; i++)
            {
                float x = -w * 0.3f + i * w * 0.3f;
                NeonDraw.Line(arrows.transform, "Chevron" + i, c, lineWidth, false,
                    new[] { new Vector3(x - 0.12f, 0.12f), new Vector3(x + 0.12f, 0.3f), new Vector3(x - 0.12f, 0.48f) }, 6);
            }
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(w * 0.9f, 0.35f);
            col.offset = new Vector2(0f, 0.175f);
            go.AddComponent<SpeedPad>();
            Track(go, left + w);
        }

        void MakeWind(float left, float right, float top, float height)
        {
            var go = new GameObject("Wind");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(left, top, 0f);
            float w = right - left;
            Color edge = NeonDraw.Hdr(windColor, 0.9f, 0.35f);
            NeonDraw.Line(go.transform, "EdgeL", edge, lineWidth * 0.5f, false, new[] { Vector3.zero, new Vector3(0f, height) }, 3);
            NeonDraw.Line(go.transform, "EdgeR", edge, lineWidth * 0.5f, false, new[] { new Vector3(w, 0f), new Vector3(w, height) }, 3);
            Color streak = NeonDraw.Hdr(windColor, 1.4f, 0.7f);
            int n = Mathf.Clamp(Mathf.RoundToInt(w * 1.5f), 3, 14);
            for (int i = 0; i < n; i++)
            {
                var st = new GameObject("Streak" + i);
                st.transform.SetParent(go.transform, false);
                st.transform.localPosition = new Vector3(w * (i + 0.5f) / n, R(0f, height), 0f);
                NeonDraw.Line(st.transform, "Line", streak, lineWidth * 0.6f, false, new[] { Vector3.zero, new Vector3(0f, 0.6f) }, 4);
            }
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(w, height);
            col.offset = new Vector2(w * 0.5f, height * 0.5f);
            go.AddComponent<WindZone2D>().Setup(height - 0.6f);
            Track(go, right);
        }

        /// <summary>Gravity gate. On the floor it flips you up; hanging from the ceiling it brings you back down.</summary>
        void MakeGravityGate(float x, float surfaceY, bool toCeiling)
        {
            const float w = 0.8f, h = 0.9f;   // half the runner's height: easy to jump over when you must avoid it
            var go = new GameObject(toCeiling ? "GravityGateUp" : "GravityGateDown");
            go.transform.SetParent(transform, false);
            float cy = toCeiling ? surfaceY + h * 0.5f : surfaceY - h * 0.5f;
            go.transform.position = new Vector3(x + w * 0.5f, cy, 0f);
            Color c = NeonDraw.Hdr(gravityColor, padGlow);
            var pts = new Vector3[20];
            for (int i = 0; i < pts.Length; i++)
            {
                float a = i * Mathf.PI * 2f / pts.Length;
                pts[i] = new Vector3(Mathf.Cos(a) * w * 0.5f, Mathf.Sin(a) * h * 0.5f);
            }
            NeonDraw.Line(go.transform, "Ring", c, lineWidth, true, pts, 6);
            var arrow = new GameObject("Arrow");
            arrow.transform.SetParent(go.transform, false);
            float d = toCeiling ? 1f : -1f;
            NeonDraw.Line(arrow.transform, "Head", c, lineWidth, false,
                new[] { new Vector3(-0.2f, -0.1f * d), new Vector3(0f, 0.15f * d), new Vector3(0.2f, -0.1f * d) }, 6);
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(w, h);
            go.AddComponent<GravityGate>().flipToCeiling = toCeiling;
            Track(go, x + w);
        }

        void MakePatrolSaw(Vector2 center, float radius, float amplitude)
        {
            var go = MakeSawObject(center, radius);
            var body = go.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            go.AddComponent<MovingPlatform>().Init(center, new Vector2(amplitude, 0f), R(1.8f, 2.6f), R(0f, 1f));
            // little rail so it reads as a moving obstacle
            var rail = new GameObject("SawRail");
            rail.transform.SetParent(transform, false);
            rail.transform.position = new Vector3(center.x, center.y - radius * 0.8f + 0.06f, 0f);
            NeonDraw.Line(rail.transform, "Line", NeonDraw.Hdr(hazardColor, 0.8f, 0.5f), lineWidth * 0.6f, false,
                new[] { new Vector3(-amplitude, 0f), new Vector3(amplitude, 0f) }, 4);
            Track(rail, center.x + amplitude + radius);
            Track(go, center.x + amplitude + radius);
        }

        void MakeJumpPad(float left, float top)
        {
            const float w = 1.2f, h = 0.25f;
            var go = new GameObject("JumpPad");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(left + w * 0.5f, top, 0f);
            Color c = NeonDraw.Hdr(padColor, padGlow);
            NeonDraw.Fill(go.transform, "Fill", new Vector2(0f, h * 0.5f), new Vector2(w, h), groundFill, 1);
            NeonDraw.Line(go.transform, "Outline", c, lineWidth, true, NeonDraw.RectPoints(new Vector2(0f, h * 0.5f), new Vector2(w, h)), 6);
            var arrows = new GameObject("Arrows");
            arrows.transform.SetParent(go.transform, false);
            for (int i = 0; i < 2; i++)
            {
                float y = 0.5f + i * 0.35f;
                NeonDraw.Line(arrows.transform, "Arrow" + i, c, lineWidth, false,
                    new[] { new Vector3(-0.3f, y), new Vector3(0f, y + 0.25f), new Vector3(0.3f, y) }, 6);
            }
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(w * 0.9f, 0.35f);      // only the pad surface: any jump clears it (needed to avoid the pad)
            col.offset = new Vector2(0f, 0.175f);
            go.AddComponent<JumpPad>();
            Track(go, left + w);
        }

        void MakeSaw(Vector2 center, float radius, float bobAmplitude)
        {
            var go = MakeSawObject(center, radius);
            if (bobAmplitude > 0f)
            {
                var body = go.AddComponent<Rigidbody2D>();
                body.bodyType = RigidbodyType2D.Kinematic;
                go.AddComponent<MovingPlatform>().Init(center, new Vector2(0f, bobAmplitude), R(1.6f, 2.4f), R(0f, 1f));
            }
            Track(go, center.x + radius);
        }

        GameObject MakeSawObject(Vector2 center, float radius)
        {
            var go = new GameObject("Saw");
            go.transform.SetParent(transform, false);
            go.transform.position = center;

            var blade = new GameObject("Blade");
            blade.transform.SetParent(go.transform, false);
            const int teeth = 12;
            var pts = new Vector3[teeth * 2];
            for (int i = 0; i < pts.Length; i++)
            {
                float a = i * Mathf.PI * 2f / pts.Length;
                float r = (i % 2 == 0) ? radius : radius * 0.75f;
                pts[i] = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
            }
            Color c = NeonDraw.Hdr(hazardColor, hazardGlow);
            NeonDraw.Line(blade.transform, "Teeth", c, lineWidth, true, pts, 6);
            NeonDraw.Line(blade.transform, "Hub", c, lineWidth, true, NeonDraw.CirclePoints(Vector2.zero, radius * 0.25f, 10), 6);
            blade.AddComponent<Spinner>().degreesPerSecond = -400f;

            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = radius * 0.8f;
            go.AddComponent<Hazard>();
            return go;
        }
    
        // =====================================================================
        // Mystery boxes: high risk, high value. Never on the safe line - grabbing one takes
        // a riskier jump (a full jump where a hop is enough, or a late take-off).
        // =====================================================================

        // tuned in code (not saved in the scene), so changes here always apply
        [System.NonSerialized] public float boxChance = 1f;   // 0 = no boxes (tests)
        [System.NonSerialized] public float boxFromDistance = 40f;
        [System.NonSerialized] public Color boxColor = new Color(0.95f, 0.55f, 1f);

        float nextBoxAt;   // track distance from which the next box may go (one every ~40-60 m)

        void TryPlaceBox(float x0, float x1)
        {
            if (runner == null || boxChance <= 0f || Dist(x1) < nextBoxAt) return;
            float from = Mathf.Max(x0, XOf(nextBoxAt));
            float placedX;
            bool risky = Chance(0.5f);
            bool ok = risky ? (PlaceRiskyBox(from, x1, out placedX) || PlacePlainBox(from, x1, out placedX))
                            : (PlacePlainBox(from, x1, out placedX) || PlaceRiskyBox(from, x1, out placedX));
            if (ok) nextBoxAt = Dist(placedX) + R(26f, 40f);   // + the wait for a fitting spot -> ~40-60 m apart
        }

        /// <summary>By an obstacle, off the safe line: grabbing it takes a riskier jump.</summary>
        bool PlaceRiskyBox(float x0, float x1, out float placedX)
        {
            placedX = 0f;
            var cands = new List<BotHint>();
            foreach (var h in Hints)
                if (h.kind == HintKind.Press && !h.inAir && !h.lowHop && !h.optional && h.dynamicHold == null && h.box == null && h.x >= x0 && h.x <= x1)
                    cands.Add(h);
            while (cands.Count > 0)
            {
                var h = cands[rng.Next(cands.Count)];
                cands.Remove(h);
                float gTop = GroundTopAt(h.x);
                if (float.IsNaN(gTop) || !Mathf.Approximately(gTop, GroundTopAt(h.x - 1.5f))) continue;   // must be running on flat ground
                float v = SpeedAt(Dist(h.x));
                if (!PathClear(h.x, h.hold, v, gTop)) continue;   // our model of this spot doesn't fit: skip it
                Vector2 pos; float takeX, takeHold;
                float tFull, apexFull = Apex(FullHold, v, out tFull), tPlan, apexPlan = Apex(h.hold, v, out tPlan);
                takeHold = -1f;
                // (a normal jump must clearly miss it: the head stays below the box -> > 1.6 m higher apex)
                if (Chance(0.5f) && apexFull - apexPlan > 1.6f)
                {
                    // high above the jump: only a full-height jump grabs it
                    pos = new Vector2(h.x + v * tFull, gTop + 0.9f + apexFull - 0.15f);
                    takeX = h.x;
                    if (PathWindowClear(takeX, FullHold, v, gTop)) takeHold = FullHold;
                }
                else
                {
                    // a normal take-off is ~2 m up by then (clearly above it); taking off ~0.16 s late runs through it
                    pos = new Vector2(h.x + v * 0.26f, gTop + 0.9f);
                    takeX = h.x + v * 0.16f;
                    for (float hold = h.hold; hold <= FullHold + 0.001f; hold += 0.06f)
                        if (PathWindowClear(takeX, hold, v, gTop)) { takeHold = hold; break; }
                }
                if (takeHold < 0f) continue;   // high risk is fine, impossible is not
                if (BlockedAt(new Rect(pos.x - 0.6f, pos.y - 0.6f, 1.2f, 1.2f))) continue;
                if (NearSpecial(pos.x, 12f)) continue;   // not where gravity is flipped, wind lifts or a pad launches you
                h.box = MakeMysteryBox(pos);
                h.boxX = takeX;
                h.boxHold = takeHold;
                placedX = pos.x;
                return true;
            }
            return false;
        }

        const float PlainBoxHold = 0.15f;      // a short hop reaches a box floating over plain ground
        const float PlainBoxHeight = 2.6f;     // its centre above the ground: you run underneath it if you don't jump

        /// <summary>Floating over a plain stretch: jump if you want it, run underneath if you don't.</summary>
        bool PlacePlainBox(float x0, float x1, out float placedX)
        {
            placedX = 0f;
            float start = x0 + R(0f, 2f);
            for (float x = start; x <= x1; x += 0.75f)
            {
                float gTop = GroundTopAt(x);
                if (float.IsNaN(gTop)) continue;
                float v = SpeedAt(Dist(x));
                float tApex;
                Apex(PlainBoxHold, v, out tApex);
                float takeoff = x - v * tApex;
                // flat ground from before the take-off to after the landing
                bool flat = true;
                for (float sx = takeoff - 1f; sx <= x + v * 0.45f; sx += 0.5f)
                {
                    float t2 = GroundTopAt(sx);
                    if (float.IsNaN(t2) || Mathf.Abs(t2 - gTop) > 0.01f) { flat = false; break; }
                }
                if (!flat) continue;
                // nothing to jump here anyway (we must be on the ground, not mid-jump over something)
                bool busy = false;
                foreach (var h in Hints)
                    if (h.x2 >= takeoff - v * 0.6f && h.x <= x + v * 0.5f) { busy = true; break; }
                if (busy) continue;
                var pos = new Vector2(x, gTop + PlainBoxHeight);
                if (BlockedAt(new Rect(pos.x - 0.6f, pos.y - 0.6f, 1.2f, 1.2f))) continue;
                if (BlockedAt(new Rect(takeoff - 1f, gTop + 0.05f, x + v * 0.6f - takeoff + 1f, 2.2f), true)) continue;   // a clear stretch
                if (NearSpecial(x, 12f)) continue;
                if (!PathWindowClear(takeoff, PlainBoxHold, v, gTop)) continue;
                var box = MakeMysteryBox(pos);
                AddHint(new BotHint { kind = HintKind.Press, x = takeoff, x2 = takeoff, hold = PlainBoxHold, optional = true, box = box, boxX = takeoff, boxHold = PlainBoxHold });
                placedX = x;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Can a jump from takeX (on ground at gTop) with this hold land safely? Simulates the arc and checks
        /// the runner's body against everything solid or dangerous, then the landing spot.
        /// </summary>
        bool PathClear(float takeX, float hold, float v, float gTop)
        {
            float gUp = Mathf.Abs(Physics2D.gravity.y) * runner.gravityScale;
            float gDown = gUp * runner.fallGravityMultiplier;
            float y = 0f, vy = runner.jumpVelocity, t = 0f, holdEff = hold + 0.02f;
            const float dt = 0.01f;
            bool cut = false;
            for (int i = 0; i < 400; i++)
            {
                if (!cut && t >= holdEff && vy > 0f) { vy *= runner.jumpCutMultiplier; cut = true; }
                vy -= (vy < 0f ? gDown : gUp) * dt;
                y += vy * dt;
                t += dt;
                float x = takeX + v * t;
                if (i % 3 == 0 && BlockedAt(new Rect(x - 0.25f, gTop + y + 0.12f, 0.5f, 1.6f), true)) return false;
                if (vy < 0f)
                {
                    float gt = GroundTopAt(x, true);
                    if (!float.IsNaN(gt) && gTop + y <= gt + 0.02f && gTop + y >= gt - 0.4f)
                        return !BlockedAt(new Rect(x - 0.25f, gt + 0.1f, Mathf.Max(1.5f, v * 0.15f), 1.6f), true);   // room to land
                    if (gTop + y < KillY + 2f) return false;
                }
            }
            return false;
        }

        /// <summary>Safe even when you take off a little early or late (~0.06 s either way): risky, not pixel-perfect.</summary>
        bool PathWindowClear(float takeX, float hold, float v, float gTop)
        {
            float w = v * 0.06f;
            return PathClear(takeX, hold, v, gTop) && PathClear(takeX - w, hold, v, gTop) && PathClear(takeX + w, hold, v, gTop);
        }

        bool NearSpecial(float x, float range)
        {
            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                var go = pieces[i].go;
                if (go == null) continue;
                if (go.name == "Ceiling" || go.name == "CeilingSlab")
                {
                    // the stretch you run upside down: the whole ceiling, plus room either side
                    var bc = go.GetComponent<BoxCollider2D>();
                    if (bc != null)
                    {
                        float c0 = go.transform.position.x + bc.offset.x, hw = bc.size.x * 0.5f;
                        if (x > c0 - hw - range && x < c0 + hw + range) return true;
                    }
                    continue;
                }
                if (Mathf.Abs(go.transform.position.x - x) > range + 10f) continue;
                if (go.GetComponentInChildren<GravityGate>() == null && go.GetComponentInChildren<WindZone2D>() == null
                    && go.GetComponentInChildren<JumpPad>() == null) continue;
                var col = go.GetComponentInChildren<Collider2D>();
                float cx = col != null ? col.transform.TransformPoint(col.offset).x : go.transform.position.x;
                if (Mathf.Abs(cx - x) < range) return true;
            }
            return false;
        }

        /// <summary>Highest feet height of a jump with this hold, and when it's reached.</summary>
        float Apex(float hold, float v, out float tApex)
        {
            float best = 0f; tApex = 0f;
            for (float t = 0.02f; t < 1f; t += 0.02f)
            {
                float y = FeetAt(hold, v, v * t);
                if (y < -1f) break;
                if (y > best) { best = y; tApex = t; }
            }
            return best;
        }

        MysteryBox MakeMysteryBox(Vector2 center)
        {
            var go = new GameObject("MysteryBox");
            go.transform.SetParent(transform, false);
            go.transform.position = center;
            var body = new GameObject("Body");
            body.transform.SetParent(go.transform, false);
            Color c = NeonDraw.Hdr(boxColor, 2.4f);
            const float s = 0.8f;
            NeonDraw.Fill(body.transform, "Fill", Vector2.zero, new Vector2(s, s), groundFill, 8);
            NeonDraw.Line(body.transform, "Outline", c, lineWidth, true, NeonDraw.RectPoints(Vector2.zero, new Vector2(s, s)), 9);
            var q = new[]
            {
                new Vector3(-0.15f, 0.13f), new Vector3(-0.12f, 0.21f), new Vector3(-0.04f, 0.25f), new Vector3(0.06f, 0.25f),
                new Vector3(0.14f, 0.2f), new Vector3(0.16f, 0.11f), new Vector3(0.1f, 0.04f), new Vector3(0.02f, 0f),
                new Vector3(0f, -0.05f), new Vector3(0f, -0.1f),
            };
            NeonDraw.Line(body.transform, "Q", c, lineWidth * 0.9f, false, q, 9);
            NeonDraw.Line(body.transform, "Dot", c, lineWidth * 1.1f, false, new[] { new Vector3(0f, -0.18f), new Vector3(0f, -0.21f) }, 9);
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(0.95f, 0.95f);
            var box = go.AddComponent<MysteryBox>();
            Track(go, center.x + 1f);
            return box;
        }

        /// <summary>Top of the ground under x (NaN over a gap). Computed from the pieces we built.</summary>
        public float GroundTopAt(float x, bool platformsToo = false)
        {
            float best = float.NaN;
            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                var go = pieces[i].go;
                if (go == null) continue;
                if (go.name != "Ground" && !(platformsToo && go.name == "FloatingPlatform")) continue;
                var bc = go.GetComponent<BoxCollider2D>();
                if (bc == null) continue;
                Vector2 c = (Vector2)go.transform.position + bc.offset;
                if (x < c.x - bc.size.x * 0.5f || x > c.x + bc.size.x * 0.5f) continue;
                float top = c.y + bc.size.y * 0.5f;
                if (float.IsNaN(best) || top > best) best = top;
            }
            return best;
        }

        /// <summary>Is anything solid, dangerous or moving inside this area?</summary>
        bool BlockedAt(Rect r, bool runnerPath = false)
        {
            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                var go = pieces[i].go;
                if (go == null || pieces[i].endX < r.xMin - 12f || go.transform.position.x > r.xMax + 20f) continue;
                if (go.GetComponentInChildren<MovingPlatform>() != null)
                {
                    if (Mathf.Abs(go.transform.position.x - r.center.x) < 6f) return true;
                    continue;
                }
                foreach (var col in go.GetComponentsInChildren<Collider2D>(true))
                {
                    bool counts = !col.isTrigger || col.GetComponentInParent<Hazard>() != null
                                  || (!runnerPath && (col.GetComponentInParent<MysteryBox>() != null || col.GetComponentInParent<JumpOrb>() != null));
                    if (!counts) continue;
                    Rect cr;
                    var t = col.transform;
                    if (col is BoxCollider2D)
                    {
                        var b = (BoxCollider2D)col;
                        Vector2 c = t.TransformPoint(b.offset);
                        Vector2 sz = Vector2.Scale(b.size, new Vector2(Mathf.Abs(t.lossyScale.x), Mathf.Abs(t.lossyScale.y)));
                        cr = new Rect(c - sz * 0.5f, sz);
                    }
                    else if (col is CircleCollider2D)
                    {
                        var cc = (CircleCollider2D)col;
                        Vector2 c = t.TransformPoint(cc.offset);
                        float rad = cc.GetComponentInParent<JumpOrb>() != null ? 0.6f : cc.radius * Mathf.Abs(t.lossyScale.x);
                        cr = new Rect(c.x - rad, c.y - rad, rad * 2f, rad * 2f);
                    }
                    else cr = new Rect(col.bounds.min, col.bounds.size);
                    if (cr.Overlaps(r)) return true;
                }
            }
            return false;
        }

        /// <summary>
        /// A safe place to put a runner (teleport): flat ground, nothing around, searching forward
        /// from x for up to range meters. Returns the runner's centre position.
        /// </summary>
        public bool FindSafeSpot(float x, float range, out Vector3 spot)
        {
            spot = Vector3.zero;
            for (float cx = x; cx < x + range; cx += 0.5f)
            {
                float top = GroundTopAt(cx);
                if (float.IsNaN(top)) continue;
                bool flat = true;
                for (float dx = -1f; dx <= 3f; dx += 0.5f)
                {
                    float t2 = GroundTopAt(cx + dx);
                    if (float.IsNaN(t2) || Mathf.Abs(t2 - top) > 0.01f) { flat = false; break; }
                }
                if (!flat) continue;
                if (BlockedAt(new Rect(cx - 1f, top + 0.05f, 4.5f, 2.6f))) continue;
                spot = new Vector3(cx, top + 0.92f, 0f);
                return true;
            }
            return false;
        }
    }
}
