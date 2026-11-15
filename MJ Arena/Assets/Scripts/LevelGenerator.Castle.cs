using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    // =====================================================================
    // DARK MAGE CASTLE 2.5 km (docs/design/CASTLE_2500_PLAN.md). This map only: floors stacked 7 m apart, paths that split
    // and merge again, castle obstacles. Nothing here is a LevelGenerator default - NEON GAUNTLET and the sprint
    // maps never come through this file (`castle` is set only for Maps.CastleFullActive).
    //
    // Floors ("lanes"): lane 0 is the ground ("Ground" pieces, so teleports, second life and boxes' safe spots
    // keep using it); lanes 1 and 2 are stone slabs ("CastleFloor", 0.8 m thick). 0-2000 m: shared stretches on
    // lane 0 and 3-4 branches (two paths, sometimes three) where a chandelier or a blue mirror takes you up and
    // the upper slab ending (or a hole in it) drops you back down. 2000-2500 m: the normal flat straight.
    // Like every track: built from the seed in x order, placement checks use only what we built (never live
    // positions), speed and difficulty depend only on distance.
    // =====================================================================
    public partial class LevelGenerator
    {
        public const float CastleLaneGap = 7f;
        const float SlabThick = 0.8f, RingHeight = 3.9f, CastleEnd = 1960f, DeadlyFrom = 500f;
        bool castle;
        /// <summary>This track is the DARK MAGE CASTLE 2.5 km.</summary>
        public bool IsCastle { get { return castle; } }
        float castleNextBranch;
        int castleBranches, castleGroup;
        // what the hints being added belong to (CastleTagHint)
        float tagLo = float.NegativeInfinity, tagHi = float.PositiveInfinity;
        int tagGroup, tagOption;

        float LaneTop(int ln) { return baseGroundY + ln * CastleLaneGap; }

        void ResetCastle()
        {
            tagLo = float.NegativeInfinity; tagHi = float.PositiveInfinity; tagGroup = tagOption = 0;
            castleBranches = 0; castleGroup = 0; castleBoulders = 0; castleSpirits = 0; towerDone = false; spiritDone = false;
            recentKinds.Clear();
            lanes[0] = lanes[1] = lanes[2] = null;
            ClearExits();
            if (!castle) return;   // (no random numbers drawn on other tracks: their seeds stay the same)
            if (castleNew) MakeFloorChase();
            castleNextBranch = castleAction ? R(60f, 100f) : R(220f, 290f);
        }

        void CastleTagHint(BotHint h)
        {
            h.bandLo = tagLo; h.bandHi = tagHi;
            if (h.group == 0) { h.group = tagGroup; h.option = tagOption; }
        }

        /// <summary>Hints from here on are for runners on this floor (centre between 1 m below and 6 m above it).</summary>
        void TagLane(int ln) { tagLo = LaneTop(ln) - 1f; tagHi = LaneTop(ln) + 6f; }
        void TagOption(int group, int option) { tagGroup = group; tagOption = option; }
        int NewChoice(int options, int right)
        {
            castleGroup++;
            Choices[castleGroup] = new Choice { options = options, right = right };
            return castleGroup;
        }

        // ---------- the floors of the stretch being built ----------

        class Lane
        {
            public int ln;
            public float top, from, to;
            public bool topLane, slabAbove, blueUsed;
            /// <summary>Where obstacles (with their run-up and landing) and gaps are.</summary>
            public readonly List<Vector2> busy = new List<Vector2>();
            /// <summary>Kept clear: where mirrors / doors put you, where the floor above drops you, chandeliers.</summary>
            public readonly List<Vector2> reserved = new List<Vector2>();
            /// <summary>The gadgets alone (a box planned where one ended up is dropped) and the planned box spots
            /// (small obstacles keep out of them).</summary>
            public readonly List<Vector2> feat = new List<Vector2>(), boxZones = new List<Vector2>();
            /// <summary>Holes you can drop through to the floor below (a spirit chase ends at one).</summary>
            public readonly List<Vector2> holes = new List<Vector2>();
            public readonly List<float> mirrors = new List<float>();
            /// <summary>Where an obstacle really stands (its own extent, no run-up): the density pass fills between them.</summary>
            public readonly List<Vector2> solid = new List<Vector2>();
            /// <summary>A hole planned here (the spirit chase's escape; 0 = none).</summary>
            public float forcedHole;
            /// <summary>A blue mirror planned here (a chase's escape; 0 = none), to that floor.</summary>
            public float forcedMirror;
            public Lane mirrorTo;
            public static bool Hits(List<Vector2> l, float a, float b)
            {
                foreach (var r in l) if (a < r.y && b > r.x) return true;
                return false;
            }
            public bool Free(float a, float b) { return !Hits(busy, a, b) && !Hits(reserved, a, b); }
            public bool Covers(float a, float b) { return from <= a && to >= b; }
        }
        readonly Lane[] lanes = new Lane[3];

        Lane NewLane(int ln, float from, float to, bool topLane, bool slabAbove)
        {
            var l = new Lane { ln = ln, top = LaneTop(ln), from = from, to = to, topLane = topLane, slabAbove = slabAbove };
            lanes[ln] = l;
            return l;
        }

        /// <summary>A stretch kept clear for whoever arrives there (a landing, a drop, a mirror's way out). Practice: the
        /// first 60 % of it is enough - the whole of it left a floor with hardly an obstacle.</summary>
        /// Now also at most 14 m (~1.5 s of running after a landing): long landing spans left whole floors nearly empty.
        Vector2 Land(float a, float b) { return new Vector2(a, castleNew ? a + Mathf.Min((b - a) * 0.6f, 14f) : b); }

        /// <summary>The floor under a hole at x0..x1 is clear for whoever drops through it.</summary>
        bool LowerFree(Lane below, float x0, float x1, float v)
        {
            float b = x1 + v * 1.3f + 2f;
            return below != null && below.Covers(x0 - 0.5f, b) && !Lane.Hits(below.busy, x0 - 0.5f, b);
        }

        static void Feat(Lane L, Vector2 r) { L.busy.Add(r); L.feat.Add(r); }

        /// <summary>An obstacle on the ground floor: second life comes back to before it.</summary>
        void CastleSection(Lane L, float a, float b)
        {
            L.solid.Add(new Vector2(a, b));
            if (L.ln == 0) sections.Add(new Section { start = a, end = b, speed = SpeedAt(Dist(a)) });
        }

        // ---------- building ----------

        void BuildCastleNext()
        {
            float dist = Dist(cursorX);
            // (practice: the tower right before the straight, so no long empty floor before it)
            float castleEnd = castleNew ? FlatFromDistance - 3f : CastleEnd;
            if (dist >= castleEnd)
            {
                if (castleNew && !spiritDone) { spiritDone = true; MakeFinishSpirit(XOf(FlatFromDistance) + 8f, LaneTop(0)); }
                BuildRun(Mathf.Max(1f, XOf(FlatFromDistance) - cursorX), false);
                return;
            }
            if ((castleAction || castleBranches < 4) && dist >= castleNextBranch)
            {
                if (dist + 240f < (castleNew ? FlatFromDistance - TowerBefore : CastleEnd)) { BuildBranch(); return; }
                castleBranches = 4;   // too close to the straight: no more branches
                castleNextBranch = float.MaxValue;
            }
            // practice: the library tower just before the straight (its 500 m sprint)
            if (castleNew && !towerDone && dist >= FlatFromDistance - TowerBefore)
            {
                towerDone = true;
                if (BuildTower()) return;
            }
            // a shared stretch: one floor, castle obstacles (in the "more action" castle short and rare)
            float stop = XOf(castleNew && !towerDone ? FlatFromDistance - TowerBefore : castleEnd);
            float endX = Mathf.Min(cursorX + (castleNew ? R(35f, 60f) : castleAction ? R(20f, 40f) : R(80f, 120f)), stop);
            if (stop - endX < (castleAction ? 25f : 40f)) endX = stop;
            lanes[1] = lanes[2] = null;
            var L0 = NewLane(0, cursorX, endX, true, false);
            PlanBoxes(cursorX, endX);
            FillLane(L0, cursorX, endX);
            PlaceBoxes();
            cursorX = endX;
        }

        /// <summary>
        /// Paths split: the ground floor goes on under a slab (the upper path); sometimes a third floor on top. You go
        /// up by a chandelier at the start (or a blue mirror on the way), and down through holes, blue mirrors or at
        /// the end, where the upper slabs stop over a clear landing. All paths are as long as each other.
        /// </summary>
        void BuildBranch()
        {
            float xs = cursorX, v = SpeedAt(Dist(xs));
            int n = castleAction ? (Chance(0.6f) ? 3 : 2) : (castleBranches > 0 && Chance(0.35f) ? 3 : 2);
            float len = castleAction ? R(150f, 240f) : R(130f, 190f);
            float top0 = LaneTop(0);
            // the way up: a chandelier under an opening in the ceiling (the upper slab starts where its throw lands),
            // in the "more action" castle sometimes floating brick cubes instead
            float px = xs + v * 0.8f + 5f;
            var cubes1 = castleAction && Chance(0.5f) ? new List<Rect>() : null;
            float S1 = cubes1 != null ? PlanCubes(px, top0, v, cubes1) : PlanUp(px, top0, v);
            float E1 = Mathf.Max(xs + len, S1 + 90f);
            float vE = SpeedAt(Dist(E1));
            float S2 = 0f, E2 = 0f, px2 = 0f, v1 = SpeedAt(Dist(S1));
            List<Rect> cubes2 = null;
            if (n == 3)
            {
                px2 = S1 + v1 * 1.0f + 8f;
                cubes2 = castleAction && Chance(0.5f) ? new List<Rect>() : null;
                S2 = cubes2 != null ? PlanCubes(px2, LaneTop(1), v1, cubes2) : PlanUp(px2, LaneTop(1), v1);
                E2 = E1 - vE * 1.2f - 14f;
                if (E2 - S2 < 45f) n = 2;
            }
            float endX = E1 + vE * 1.1f + 4f;   // the ground floor goes on until everyone dropping from above has landed

            var L0 = NewLane(0, xs, endX, false, true);
            var L1 = NewLane(1, S1, E1, n == 2, n == 3);
            var L2 = n == 3 ? NewLane(2, S2, E2, true, false) : null;
            if (L2 == null) lanes[2] = null;

            // the chandelier and its throw (practice: just the run-up, the jump into it and its whole swing - under the
            // throw the floor goes on with obstacles for whoever stays down)
            // (a cube climb: from its run-up on, not from the stretch's start - that kept the whole ground floor before it empty)
            L0.reserved.Add(castleNew && cubes1 == null ? new Vector2(px - v * 0.6f - 2f, px + 6f)
                : new Vector2(castleNew ? Mathf.Max(xs, px - v * 1.2f - 3f) : xs, Mathf.Max(S1, px + 4f) + v * 0.9f + 3f));
            L0.reserved.Add(Land(E1 - 2f, endX));                                  // landing from the upper path
            // the way up (cubes / chandelier) is built after the floors are filled: mark it now, so the density pass
            // doesn't put a block between the cubes or under the ring
            L0.solid.Add(cubes1 != null ? new Vector2(cubes1[0].xMin - 1f, cubes1[cubes1.Count - 1].xMax + 2f) : new Vector2(px - 3f, px + 3f));
            L1.reserved.Add(Land(S1, S1 + v1 * 0.9f + 4f));                        // landing from the throw
            if (L2 != null)
            {
                float v2 = SpeedAt(Dist(S2)), vE2 = SpeedAt(Dist(E2));
                L1.reserved.Add(castleNew && cubes2 == null ? new Vector2(px2 - v1 * 0.6f - 2f, px2 + 6f) : new Vector2(px2 - v1 * 0.8f - 4f, Mathf.Max(S2, px2 + 4f) + v1 * 0.9f + 3f));
                L1.reserved.Add(Land(E2 - 2f, E2 + vE2 * 1.1f + 4f));
                L1.solid.Add(cubes2 != null ? new Vector2(cubes2[0].xMin - 1f, cubes2[cubes2.Count - 1].xMax + 2f) : new Vector2(px2 - 3f, px2 + 3f));
                L2.reserved.Add(Land(S2, S2 + v2 * 0.9f + 4f));
            }

            // a chase on every branch from 250 m on: the boulder and the spirit taking turns
            bool boulderBranch = castleAction && Dist(xs) >= 250f && castleBoulders < 8 && castleBranches % 2 == 0;
            bool spiritBranch = castleAction && Dist(xs) >= 250f && !boulderBranch && castleSpirits < 8;
            float boulderMirror = 0f;
            if (spiritBranch) PlanSpiritEscape(L2 ?? L1, L2 != null ? L1 : L0);
            if (boulderBranch && Chance(0.5f)) boulderMirror = PlanMirrorEscape(L0, L1, S1 + v1 * 0.9f + 10f);
            PlanBoxes(xs, endX);
            FillLane(L0, xs, endX);
            FillLane(L1, S1, E1);
            if (L2 != null) FillLane(L2, S2, E2);
            if (cubes1 != null) UpCubes(L0, cubes1, S1, L1); else UpChandelier(L0, px, S1, L1);
            if (L2 != null) { if (cubes2 != null) UpCubes(L1, cubes2, S2, L2); else UpChandelier(L1, px2, S2, L2); }
            // the ways off each floor, for the practice floor chases
            AddExit(0, px);
            if (L2 != null) AddExit(1, px2);
            AddLaneExits(L0); AddLaneExits(L1); if (L2 != null) AddLaneExits(L2);
            if (castleAction)
            {
                // chases: a boulder behind you on the ground floor (escape: the way up just ahead), or the Dark Mage
                // spirit on an upper floor (escape: drop through a hole)
                // (not in the first 250 m: let the run get going first)
                if (boulderBranch)
                {
                    // the escape: the way up at the start, or (sometimes) a blue mirror up further on
                    float trig = boulderMirror > 0f ? boulderMirror - 3f - SpeedAt(Dist(boulderMirror)) * 3.2f : px - 2f - v * 3f;
                    MakeChase(CastleChase.Kind.Boulder, trig, top0, E1);
                    castleBoulders++;
                }
                else if (spiritBranch) TrySpirit(L2 ?? L1);
            }
            PlaceBoxes();
            TagLane(0);

            castleBranches++;
            castleNextBranch = Dist(E1) + (castleAction ? R(20f, 50f) : R(300f, 380f));
            cursorX = endX;
        }

        /// <summary>A chandelier on `L` that throws you up onto `up` (a free choice: the paths are equal).</summary>
        void UpChandelier(Lane L, float px, float slabStart, Lane up)
        {
            float v = SpeedAt(Dist(px));
            MakeChandelier(px, L.top, true, slabStart, slabStart + v * 0.9f + 4f, up.top);
            TagLane(L.ln);
            int g = NewChoice(2, 0);
            Choices[g].upOption = 2;
            float takeoff = px - 0.5f - v * 0.22f;
            TagOption(g, 1); HintAvoid(takeoff - 2f, px + 1.5f);   // stay on this floor: no jumping under it
            TagOption(g, 2); HintPress(takeoff, FullHold);         // jump into it (the throw is the bot's own call)
            TagOption(0, 0);
        }

        /// <summary>Fills one floor from a to b: flat runs with small obstacles, and castle gadgets between them.</summary>
        void FillLane(Lane L, float a, float b)
        {
            pendingLane = L.ln;
            pendingFloor.Clear();
            TagLane(L.ln);
            TagOption(0, 0);
            float x = a;
            int guard = 0;
            // 1-2 MYSTERY mirrors on every floor stretch (developer): spread over it, built when the filling gets there
            var mystery = new List<float>();
            int mysteryBuilt = 0;
            if (castleAction && b - a > 40f)
            {
                int n = b - a > 120f && Chance(0.5f) ? 2 : 1;
                // (the first one early enough that a miss still leaves room to try again further on)
                for (int i = 0; i < n; i++) mystery.Add(a + (b - a) * (i + 1f) / (n + 2f) + R(-5f, 5f));
                MysteryStretches++;
            }
            while (x < b - 0.5f && guard++ < 80)
            {
                float d = DifficultyAt(Dist(x)), reach = Reach(x, 0f);
                // (practice: longer runs - a 20-30 m one had room for nothing after the gadget's landing and a box)
                float run = castleNew ? Mathf.Max(4f, R(3.5f, 5f) * reach + 2f)
                          : castleAction ? Mathf.Max(4f, R(2f, 3.2f) * reach + 2f)
                                         : Mathf.Max(4f, R(2.2f, Dist(x) >= 200f ? 4f : 4.5f) * reach + Mathf.Lerp(3f, 1f, d));
                float runEnd = Mathf.Min(b, x + run);
                if (b - runEnd < 6f) runEnd = b;   // no slivers of floor at the end
                if (L.forcedHole > 0f && runEnd > L.forcedHole - 2f)
                {
                    // the planned hole comes first
                    if (L.forcedHole - 2f > x) RunLane(L, x, L.forcedHole - 2f, false);
                    x = ForcedHole(L, Mathf.Max(x, L.forcedHole - 2f));
                    L.forcedHole = 0f;
                    continue;
                }
                if (mystery.Count > 0 && runEnd > mystery[0] - 3f)
                {
                    // the planned mystery mirror comes first; no room right there: a little further on
                    float mpos = Mathf.Max(x, mystery[0] - 3f);
                    if (mpos > x) RunLane(L, x, mpos, false);
                    float nx = MysteryMirror(L, mpos, b);
                    if (nx > mpos) { mystery.RemoveAt(0); x = nx; mysteryBuilt++; continue; }
                    x = mpos;
                    mystery[0] = mpos + 13f;
                    if (mystery[0] > b - 15f) mystery.RemoveAt(0);   // (out of room on this stretch)
                    float step = Mathf.Min(b, x + 10f);
                    RunLane(L, x, step, false);
                    x = step;
                    continue;
                }
                if (L.forcedMirror > 0f && runEnd > L.forcedMirror - 3f)
                {
                    // the planned mirror comes first
                    if (L.forcedMirror - 3f > x) RunLane(L, x, L.forcedMirror - 3f, false);
                    x = ForcedMirror(L, Mathf.Max(x, L.forcedMirror - 3f), L.mirrorTo);
                    L.forcedMirror = 0f;
                    continue;
                }
                RunLane(L, x, runEnd, false, !(castleNew && x <= a + 0.01f && L.ln == 0 && lanes[1] == null));   // (practice: a shared stretch's start follows no gadget)
                x = runEnd;
                if (x >= b - 0.5f) break;
                // now and then a castle gadget (another kind if the first doesn't fit here)
                if (Chance(castleAction ? 0.9f : 0.5f)) for (int tries = 0; tries < (castleAction ? 5 : 3); tries++) { float nx = CastleFeature(L, x, b); if (nx > x) { x = nx; break; } }
            }
            // none fitted where planned: any free spot on this floor stretch will do (before the gaps get small obstacles)
            if (castleAction && b - a > 40f && mysteryBuilt == 0)
                for (float sx = a + 4f; sx < b - 12f && mysteryBuilt == 0; sx += 1.5f)
                    if (MysteryMirror(L, sx, b) > sx) mysteryBuilt++;
            if (castleAction && b - a > 40f && mysteryBuilt == 0)   // a short, crowded stretch: one way will do
                for (float sx = a + 4f; sx < b - 8f && mysteryBuilt == 0; sx += 1.5f)
                    if (MysteryMirror(L, sx, b, 1) > sx) mysteryBuilt++;
            if (castleAction && b - a > 40f && mysteryBuilt == 0) MysteryMissed++;
            if (L.ln >= 0 && L.ln < 3)
            {
                // (tests: how much of each floor is kept clear / busy)
                LaneLen[L.ln] += b - a;
                LaneReserved[L.ln] += Covered(L.reserved, a, b);
                LaneBusy[L.ln] += Covered(L.busy, a, b);
            }
            if (castleNew) FillGaps(L, a, b);
            if (castleNew) EnsureDensity(L, a, b);
            TagOption(0, 0);
            FlushFloor();
        }

        /// <summary>
        /// No long empty floor (developer: "often a whole floor has hardly any obstacles - boring"): wherever more than
        /// ~1.1 s of running passes between two obstacles (with their run-ups and landings), a small one (a book or a low block) goes
        /// in the middle - again until no such stretch is left. Never into a gadget's zone, a hole, a box's hop or the
        /// first metres after a landing.
        /// </summary>
        void EnsureDensity(Lane L, float a, float b)
        {
            for (int pass = 0; pass < 4; pass++)
            {
                // every obstacle's real extent with its run-up before and its landing after (a gadget's whole zone
                // was far wider than that: whole floors stayed bare between them)
                var taken = new List<Vector2>();
                foreach (var o in L.solid) { float vo = SpeedAt(Dist(o.x)); taken.Add(new Vector2(o.x - vo * 0.8f - 1f, o.y + Reach(o.y, 0f) * 0.8f + 1f)); }
                taken.AddRange(L.holes);   // (box hops don't split a stretch: nothing just goes into them)
                taken.Add(new Vector2(a - 1f, a + 6f));
                taken.Add(new Vector2(b - 6f, b + 1f));
                taken.Sort((p, q) => p.x.CompareTo(q.x));
                int added = 0;
                float from = a;
                for (int i = 0; i <= taken.Count; i++)
                {
                    float to = i < taken.Count ? taken[i].x : b;
                    float v = SpeedAt(Dist(from));
                    if (to - from > v * 1.1f + 4f)
                    {
                        // the middle, or the nearest spot to it that is clear (a landing, a box's hop)
                        float mid = (from + to) * 0.5f, half = (to - from) * 0.5f - v * 0.6f - 2f;
                        for (float off = 0f; off <= half; off += 1.5f)
                        {
                            if (DensityBlock(L, mid + off, v) || (off > 0f && DensityBlock(L, mid - off, v))) { added++; break; }
                        }
                    }
                    if (i < taken.Count) from = Mathf.Max(from, taken[i].y);
                }
                DensityAdded += added;
                if (added == 0) break;
            }
        }

        /// <summary>A book or a low block at c (always one jump); false where a landing needs the floor clear.</summary>
        bool DensityBlock(Lane L, float c, float v)
        {
            DensityGaps++;
            // a kept-clear stretch (a landing, a mirror's way out) only needs its first ~0.8 s clear: whoever arrives
            // there has time to jump after that
            foreach (var r in L.reserved)
                if (c + 1.5f > r.x - 2f && c - 1.5f < r.y && c - r.x < v * 0.8f + 3f) { DensityNoReserved++; return false; }
            if (Lane.Hits(L.boxZones, c - 3f, c + 3f)) return false;    // not into a box's hop
            bool floor = false;                                          // and only on the floor (not over a pit)
            foreach (var f in pendingFloor) if (f.x <= c - 2f && f.y >= c + 2f) { floor = true; break; }
            if (!floor) { DensityNoFloor++; return false; }
            // mostly books (a frog for a moment, not a crash), now and then a low block
            bool book = Chance(0.7f);
            float w = book ? 0.8f * S : R(0.8f, 1.1f) * S, h = book ? 0.35f * S : 0.8f * S;
            float x = c - w * 0.5f;
            if (book) MakeBook(x, L.top);
            else MakeStone("CastleWall", x, x + w, L.top + h, L.top, Mathf.RoundToInt(h / 0.4f), CastleLook.Edge);
            HintJumpOver(x, x + w, h);
            L.busy.Add(new Vector2(x - v * 0.5f, x + w + Reach(x, 0f) * 0.8f));
            CastleSection(L, x, x + w);
            return true;
        }

        /// <summary>Tests: small obstacles the density pass added.</summary>
        public static int DensityAdded, DensityGaps, DensityNoReserved, DensityNoFloor;

        /// <summary>Tests: floor stretches that should get a mystery mirror, and those that got none.</summary>
        public static int MysteryStretches, MysteryMissed;
        public static readonly float[] LaneLen = new float[3], LaneReserved = new float[3], LaneBusy = new float[3];
        public static readonly int[] SmallPlaced = new int[3], SmallClear = new int[3], SmallNoRoom = new int[3], SmallCalls = new int[3];
        public static readonly float[] SmallSpan = new float[3];

        static float Covered(List<Vector2> spans, float a, float b)
        {
            var l = new List<Vector2>();
            foreach (var r in spans) { float x0 = Mathf.Max(a, r.x), x1 = Mathf.Min(b, r.y); if (x1 > x0) l.Add(new Vector2(x0, x1)); }
            l.Sort((p, q) => p.x.CompareTo(q.x));
            float sum = 0f, end = float.MinValue;
            foreach (var r in l) { float s0 = Mathf.Max(r.x, end); if (r.y > s0) sum += r.y - s0; end = Mathf.Max(end, r.y); }
            return sum;
        }

        /// <summary>
        /// Practice: whatever stretch of this floor still has nothing on it (not an obstacle with its run-up and landing,
        /// not a spot kept clear for a landing or a box) gets small obstacles too - no long empty floor.
        /// </summary>
        void FillGaps(Lane L, float a, float b)
        {
            var taken = new List<Vector2>();
            taken.AddRange(L.busy); taken.AddRange(L.reserved); taken.AddRange(L.boxZones); taken.AddRange(L.holes);
            taken.Sort((p, q) => p.x.CompareTo(q.x));
            float from = a + 2f;
            var gaps = new List<Vector2>();
            foreach (var r in taken)
            {
                if (r.y <= from) continue;
                if (r.x > from) gaps.Add(new Vector2(from, Mathf.Min(r.x, b)));
                from = Mathf.Max(from, r.y);
                if (from >= b) break;
            }
            if (from < b) gaps.Add(new Vector2(from, b));
            // (each gap starts where the jump before it has landed: room to take off again first)
            foreach (var g in gaps)
            {
                float run = SpeedAt(Dist(g.x)) * 0.5f + 1f;
                if (g.y - g.x - run >= 12f) PlaceSmalls(L, g.x + run, g.y - 1f, DifficultyAt(Dist(g.x)), false);
            }
        }

        /// <summary>Flat floor with small obstacles (books, walls, illusion walls, bats), denser further on.</summary>
        void RunLane(Lane L, float left, float right, bool forceBusy, bool afterGadget = true)
        {
            CastleFloorPiece(L.ln, left, right);
            float d = DifficultyAt(Dist(left));
            bool busyStretch = forceBusy || Dist(left) >= 200f;
            if (castleAction) { if (!forceBusy && Chance(Mathf.Lerp(0.06f, 0f, d))) return; }   // hardly ever calm
            else if (!busyStretch && Chance(Mathf.Lerp(0.45f, 0.1f, d))) return;   // a calm stretch
            PlaceSmalls(L, left, right, d, afterGadget);
        }

        /// <summary>Small obstacles one after another along [left, right] (`afterGadget`: a gadget's jump may land past
        /// `left`, so room to take off again before the first one).</summary>
        void PlaceSmalls(Lane L, float left, float right, float d, bool afterGadget)
        {
            if (L.ln >= 0 && L.ln < 3) { SmallCalls[L.ln]++; SmallSpan[L.ln] += right - left; }
            float reach = Reach(left, 0f);
            float x = left + (castleAction ? Mathf.Max(2.5f, reach * 0.4f) : Mathf.Max(3f, reach * 0.6f));
            if (castleAction && afterGadget) { smallLand = left + SpeedAt(Dist(left)) * 0.15f; x = Mathf.Max(x, smallLand + SpeedAt(Dist(left)) * 0.4f + 1f); }
            if (!afterGadget) { smallLand = left - 50f; x = left + 1f; }
            int placed = 0, noRoom = 0;
            // (practice: more tries - stepping past a box's or a landing's clear spot a metre at a time used them all up)
            for (int guard = 0; guard < (castleNew ? 90 : 24) && placed < (castleAction ? 12 : 9); guard++)
            {
                float used = SmallObstacle(L, x, right, d, reach);
                if (L.ln >= 0 && L.ln < 3) { if (used < 0f) SmallNoRoom[L.ln]++; else if (used == 0f) SmallClear[L.ln]++; else SmallPlaced[L.ln]++; }
                // no room left for that one (practice: try a smaller kind first - a long one rolled at the end of a
                // short stretch used to leave the whole stretch empty)
                if (used < 0f) { if (castleNew && ++noRoom < 5) continue; break; }
                if (used == 0f) { x += castleAction ? 1f : 1.5f; continue; }        // a spot kept clear: a little further on
                placed++;
                // the next one after where this jump lands, with room to take off again
                // (the "more action" castle: back to back, so they read as one combination)
                float gap = castleAction ? reach * 0.3f + R(0f, 0.8f) * (1f - d) : reach * 0.62f + R(0.3f, 1.8f) * (1f - d) + 0.3f;
                x = Mathf.Max(x + used + gap, smallLand + SpeedAt(Dist(x)) * 0.4f + 1f);
            }
        }

        float smallLand;   // where the jump over the last small obstacle lands

        /// <summary>One small obstacle at x. Its width; 0 = this spot must stay clear; -1 = no room.</summary>
        float SmallObstacle(Lane L, float x, float right, float d, float reach)
        {
            float v = SpeedAt(Dist(x)), top = L.top;
            if (castleNew ? Lane.Hits(L.boxZones, x - 1f, x + 2.5f) : Lane.Hits(L.boxZones, x - v * 0.2f, x + 1.5f + v * 0.2f)) return 0f;   // a box spot: plain floor
            // a moving hazard needs ~8 m clear (boxes come every 20-30 m): where it doesn't fit, a plain small one
            // (book, block, bats) still does - before, the spot just stayed empty and floors were nearly bare (developer)
            if (castleAction)
            {
                float a = ActionSmall(L, x, right, d, reach);
                // (moving hazards mark where they stand too: the density pass must not put a block right next to an axe)
                if (a > 0f) { L.solid.Add(new Vector2(x, x + a)); return a; }
            }
            float wBook = 0.7f, wWall = 1.2f, wIllusion = 0.15f, wBats = d > 0.1f ? 0.6f + 0.6f * d : 0f;
            if (castleAction) { wIllusion = 0f; wBook = 0.4f; wWall = 0.6f; wBats = 1.2f; }   // (no illusion walls; mostly bats)
            float roll = R(0f, wBook + wWall + wIllusion + wBats);
            if ((roll -= wBats) < 0f)
            {
                // bats at head height: run under them - and only then jump the thing behind them (or trust the
                // shimmer: an illusion wall right under the bats is run straight through)
                float bw = R(2.5f, 4.5f) * S;
                bool illusion = Chance(0.4f) && !castleAction;
                float fx = x + bw + 0.5f + v * 0.4f, fw = illusion ? 0f : (Chance(0.5f) ? 0.8f : R(0.8f, 1.4f)) * S;
                float end = illusion ? x + bw : fx + fw;
                if (end + reach * 0.8f > right) return -1f;
                if (Lane.Hits(L.reserved, x - v * 0.6f - 1f, end + reach * 0.8f)) return 0f;
                if (castleNew && Lane.Hits(L.boxZones, x - v * 0.6f - 1f, end + 1f)) return 0f;   // (a box hop would go into them)
                MakeBats(x, x + bw, top);
                HintAvoid(x - v * 0.6f, x + bw);
                smallLand = end;
                if (illusion) MakeIllusionWall(x + bw * 0.5f - 0.6f * S, 1.2f * S, 1.4f * S, top);
                else if (fw < 0.81f * S) { MakeBook(fx, top); smallLand = HintJumpOver(fx, fx + fw, 0.35f * S); }
                else { MakeStone("CastleWall", fx, fx + fw, top + S, top, castleAction ? 3 : 2, CastleLook.Edge); smallLand = HintJumpOver(fx, fx + fw, S); }
                L.busy.Add(new Vector2(x - v * 0.6f, end + reach * 0.8f));
                CastleSection(L, x, end);
                return end - x;
            }
            if ((roll -= wIllusion) < 0f)
            {
                // an illusion wall on its own: run through it or jump it, both are fine
                float w = 1.2f * S;
                if (x + w + reach * 0.5f > right) return -1f;
                if (Lane.Hits(L.reserved, x - 1f, x + w + 1f)) return 0f;
                MakeIllusionWall(x, w, 1.4f * S, top);
                smallLand = x + w;
                return w;
            }
            if ((roll -= wWall) < 0f)
            {
                // wider and taller further on (a 1.8 m wall takes a full jump)
                float w = R(0.9f, Mathf.Lerp(1.4f, 2.1f, d)), hr = R(0f, 1f);
                float h = d < 0.3f ? 1f : (d > 0.6f && hr < 0.25f ? 1.8f : (hr < 0.65f ? 1.4f : 1f));
                if (castleAction) { w *= S; h = Mathf.Min(h * S, 2.05f); w = Mathf.Min(w, MaxJumpWidth(h, v)); }   // bigger, but always jumpable
                if (x + w + reach * 0.8f > right) return -1f;
                if (Lane.Hits(L.reserved, x - v * 0.5f - 1f, x + w + reach * 0.8f)) return 0f;
                if (castleNew && Lane.Hits(L.boxZones, x - 1f, x + w + 1f)) return 0f;   // (not into a box's hop)
                MakeStone("CastleWall", x, x + w, top + h, top, Mathf.RoundToInt(h / 0.4f), CastleLook.Edge);
                smallLand = HintJumpOver(x, x + w, h);
                L.busy.Add(new Vector2(x - v * 0.5f, x + w + reach * 0.8f));
                CastleSection(L, x, x + w);
                return w;
            }
            {
                float w = 0.8f * S;
                if (x + w + reach * 0.8f > right) return -1f;
                if (Lane.Hits(L.reserved, x - v * 0.5f - 1f, x + w + reach * 0.8f)) return 0f;
                if (castleNew && Lane.Hits(L.boxZones, x - 1f, x + w + 1f)) return 0f;   // (not into a box's hop)
                MakeBook(x, top);
                smallLand = HintJumpOver(x, x + w, 0.35f * S);
                L.busy.Add(new Vector2(x - v * 0.5f, x + w + reach * 0.8f));
                CastleSection(L, x, x + w);
                return w;
            }
        }

        /// <summary>One castle gadget from x (it builds its own floor). Returns where it ends (x = nothing fitted).</summary>
        float CastleFeature(Lane L, float x, float b)
        {
            if (castleAction) return ActionFeature(L, x, b);
            float dist = Dist(x), d = DifficultyAt(dist);
            bool deadly = dist >= DeadlyFrom, upper = L.ln > 0;
            bool branch = lanes[1] != null;
            float wBarrel = dist > 90f ? 0.5f : 0f;
            float wLever = 0.45f, wLottery = 0.3f, wDoors = 0.3f;
            float wChasm = upper ? 0.55f : (deadly ? 1.2f : 0f);
            float wBridge = upper || deadly ? 0.4f : 0f;
            float wAcross = L.topLane && (upper || deadly) ? 0.45f + 0.2f * d : 0f;
            float wBlue = branch && !L.blueUsed ? 0.5f : 0f;
            float wChain = 0f, wFire = 0f, wPlat = 0f;
            if (castleAction)
            {
                wChasm *= 1.8f;   // more chasms on every floor
                wChain = L.topLane && (upper || deadly) ? 1f : 0f;
                wFire = dist > 60f ? 0.5f : 0f;
                wPlat = L.topLane && (upper || deadly) ? 0.9f : 0f;
            }
            float roll = R(0f, wBarrel + wLever + wLottery + wDoors + wChasm + wBridge + wAcross + wBlue + wChain + wFire + wPlat);
            if ((roll -= wPlat) < 0f) return PlatformSwing(L, x, b, deadly);
            if ((roll -= wChain) < 0f) return ChandelierChain(L, x, b, deadly);
            if ((roll -= wFire) < 0f) return Fireballs(L, x, b);
            if ((roll -= wBlue) < 0f) return BlueMirror(L, x, b);
            if ((roll -= wAcross) < 0f) return AcrossChandelier(L, x, b, deadly);
            if ((roll -= wBridge) < 0f) return CrumbleBridge(L, x, b, deadly);
            if ((roll -= wChasm) < 0f) return Chasm(L, x, b, deadly, d);
            if ((roll -= wBarrel) < 0f) return Barrels(L, x, b);
            if ((roll -= wLever) < 0f) return LeverShelf(L, x, b);
            if ((roll -= wLottery) < 0f) return MirrorLottery(L, x, b);
            return TwoDoors(L, x, b);
        }

        /// <summary>Is the gap at e0..e1 deadly (spikes) or a hole down to the floor below? The ground floor's are
        /// always spike pits (built only from DeadlyFrom on); on an upper floor sometimes a spiked trough from DeadlyFrom on.</summary>
        bool PickDeadly(Lane L, bool deadly) { return L.ln == 0 || (deadly && Chance(castleAction ? 0.35f : 0.5f)); }

        /// <summary>A gap to jump: a spike pit / a spiked trough, or on an upper floor a hole you drop through.</summary>
        float Chasm(Lane L, float x, float b, bool deadly, float d)
        {
            float v = SpeedAt(Dist(x)), reach = Reach(x, 0f);
            float e0 = x + 2f;
            float w = R(1.6f, Mathf.Max(1.9f, reach * Mathf.Lerp(0.5f, 0.75f, d)));
            float e1 = e0 + w, end = e1 + 0.5f;
            bool spikes = PickDeadly(L, deadly);
            if (end > b - 1f || !L.Free(x, e1 + reach * 0.6f)) return x;
            if (!spikes && !LowerFree(lanes[L.ln - 1], e0, e1, v)) return x;
            CastleFloorPiece(L.ln, x, e0);
            MakePit(L, e0, e1, spikes);
            CastleFloorPiece(L.ln, e1, end);
            if (!spikes) L.holes.Add(new Vector2(e0, e1));
            float takeoff = e0 - 0.35f;
            if (!spikes && castleAction) HoleHints(L, e0, e1, v);
            else HintPress(takeoff, PlanHold(v, takeoff, e1 + 1f, 0f, -1f, 0f, e1));
            Feat(L, new Vector2(x, e1 + reach * 0.6f));
            CastleSection(L, e0, e1);
            return end;
        }

        /// <summary>A crumbling stone bridge over a gap: the stones fall away shortly after you step on them. Keep running.</summary>
        float CrumbleBridge(Lane L, float x, float b, bool deadly)
        {
            float v = SpeedAt(Dist(x)), reach = Reach(x, 0f);
            float e0 = x + 2f, w = Mathf.Max(R(6f, 9f), reach * 0.9f + 1f), e1 = e0 + w;
            bool spikes = PickDeadly(L, deadly);
            if (e1 + 2f > b - 1f || !L.Free(x, e1 + reach * 0.6f)) return x;
            if (!spikes && !LowerFree(lanes[L.ln - 1], e0, e1, v)) return x;
            CastleFloorPiece(L.ln, x, e0);
            MakePit(L, e0, e1, spikes);
            int count = Mathf.Max(1, Mathf.RoundToInt(w / 1.2f));
            float sw = w / count;
            for (int i = 0; i < count; i++)
            {
                var stone = MakeStone("CrumbleStone", e0 + i * sw, e0 + (i + 1) * sw, L.top, L.top - 0.5f, 1, crumbleColor);
                stone.AddComponent<CrumblePlatform>().Id = switchId++;
            }
            CastleFloorPiece(L.ln, e1, e1 + 2f);
            HintAvoid(e0 - v * 0.5f, e1);   // just run across
            Feat(L, new Vector2(x, e1 + reach * 0.6f));
            CastleSection(L, e0, e1);
            return e1 + 2f;
        }

        /// <summary>A chasm too wide to jump with a chandelier over it: grab it, swing, let go at the right moment.</summary>
        float AcrossChandelier(Lane L, float x, float b, bool deadly)
        {
            float v = SpeedAt(Dist(x)), reach = Reach(x, 0f);
            float px = x + v * 0.8f + 3f;
            float far = PlanAcross(px, L.top, v);
            if (float.IsNaN(far) || far < px + reach + 0.8f) return x;   // a plain jump must not make it
            float e0 = px, e1 = far, end = e1 + (castleAction ? v * 0.9f + 1f : 1f);   // (the "more action" castle: a long throw lands on plain floor)
            // practice: sometimes you jump over the pit's start into it - thrown back (leaning left), you land in the spikes
            float before = castleNew && Chance(0.5f) ? GapBeforeRing(px, L.top, v) : 0f;
            e0 = px - before;
            bool spikes = before > 0f || PickDeadly(L, deadly);
            if (end + 2f > b || !L.Free(x, e1 + v * 0.6f + 2f)) return x;
            if (!spikes && !LowerFree(lanes[L.ln - 1], e0, e1, v)) return x;
            CastleFloorPiece(L.ln, x, e0);
            MakePit(L, e0, e1, spikes);
            CastleFloorPiece(L.ln, e1, end);
            MakeChandelier(px, L.top, false, e1, e1 + 8f, L.top);
            // jump into it (from the pit's edge when the pit starts before it); the bots time the throw themselves
            HintPress(Mathf.Min(px - 0.5f - v * 0.22f, e0 - 0.35f), FullHold);
            Feat(L, new Vector2(x, e1 + v * (castleAction ? 1.4f : 0.6f) + (castleAction ? 3f : 2f)));
            CastleSection(L, x + 1f, e1);
            return end;
        }

        /// <summary>Barrels / cannonballs rolling at you along a stretch of floor: jump each one.</summary>
        float Barrels(Lane L, float x, float b)
        {
            float len = R(24f, 32f);
            float a0 = x + 2f, a1 = a0 + len, end = a1 + 3f;
            if (end > b - 1f || !L.Free(x, end)) return x;
            CastleFloorPiece(L.ln, x, end);
            // one ball per ~1.1 s of closing speed: time to land from one hop before the next ball
            int balls = Mathf.Clamp(Mathf.FloorToInt(len / ((SpeedAt(Dist(a0)) + 4.5f) * 1.1f)), 1, 2);
            bool cannon = Chance(0.5f);
            float phase = R(0f, 1f);
            float spd = castleAction ? R(3.5f, 6f) : 4.5f;
            for (int i = 0; i < balls; i++)
            {
                var ball = MakeBarrel(a0, a1, L.top, cannon, phase + (float)i / balls, 0.4f * S, spd, 0f);
                if (castleAction && Chance(0.5f)) { ball.bounce = R(0.5f, 1f); ball.bounceRate = R(3f, 5f); SpikeBall(ball); }
            }
            MakeBarrelPortal(a1, L.top);
            Feat(L, new Vector2(x, end));
            CastleSection(L, a0, a1);
            return end;
        }

        /// <summary>A torch lever on the wall and a bookshelf: hop into the lever and the shelf opens, or jump onto the shelf.</summary>
        float LeverShelf(Lane L, float x, float b)
        {
            float v = SpeedAt(Dist(x));
            float lx = x + 2f + v * 0.3f;
            float sx = lx + v * 0.7f + 2f, sw = Mathf.Max(2.6f, v * 0.3f + 1f) * S, sh = 1.9f;   // (no taller: a full jump must get onto it)
            float end = sx + sw + v * 0.8f + 2f;
            if (end > b - 1f || !L.Free(x, end)) return x;
            CastleFloorPiece(L.ln, x, end);
            MakeLeverShelf(lx, sx, sw, sh, L.top);
            int g = NewChoice(2, 1);
            TagOption(g, 1); HintPress(lx - 0.2f - v * 0.2f, 0.1f);       // hop into the lever
            TagOption(g, 2); HintPress(sx - 0.3f - v * 0.33f, FullHold);  // a full jump onto the shelf
            TagOption(0, 0);
            Feat(L, new Vector2(x, end));
            CastleSection(L, lx - 1f, sx + sw);
            return end;
        }

        /// <summary>Mirror lottery: GREEN sends you 20 m forward (run into it), RED 10 m back (jump over it).</summary>
        float MirrorLottery(Lane L, float x, float b)
        {
            float v = SpeedAt(Dist(x));
            bool green = Chance(0.5f);
            float mx = x + 12f, after = mx + v * 0.8f + 3f;
            float d0 = mx + 18.5f, d1 = mx + 21f + v * 0.6f + 3f;
            if ((green ? d1 : after) > b - 1f || !L.Free(x, after)) return x;
            if (green && !L.Free(d0, d1)) return x;
            CastleFloorPiece(L.ln, x, after);
            MakeMirror(mx, L.top, green ? CastleMirror.Kind.Forward : CastleMirror.Kind.Back,
                new Vector3(green ? mx + 20f : mx - 10f, L.top + 0.92f, 0f));
            int g = NewChoice(2, green ? 1 : 2);
            TagOption(g, 1); HintAvoid(mx - v * 0.6f, mx + 0.4f);
            TagOption(g, 2); HintJumpOver(mx - MirrorW * 0.5f, mx + MirrorW * 0.5f, MirrorH);
            TagOption(0, 0);
            Feat(L, new Vector2(x, after));
            if (green) L.reserved.Add(new Vector2(d0, d1));
            CastleSection(L, mx - 1f, mx + 1f);
            return after;
        }

        /// <summary>
        /// A MYSTERY mirror (violet, a "?" on the glass): run into it and it sends you somewhere at random - another
        /// floor, 10 m back or 20 m forward - and gives you a mystery box's effect too. Jump over it to stay.
        /// Every place it may send you is kept clear while building.
        /// </summary>
        float MysteryMirror(Lane L, float x, float b, int minWays = 2)
        {
            float v = SpeedAt(Dist(x));
            float mx = x + 3f, after = mx + v * 0.8f + 3f;
            if (after > b - 1f || !L.Free(x, after)) return x;
            var dest = new List<Vector3>();
            var keep = new List<KeyValuePair<Lane, Vector2>>();
            // forward ~20 m on this floor (the first free landing 16-30 m ahead)
            for (float fd = 20f; fd <= 30f; fd += 2f)
            {
                float f0 = mx + fd - 1.5f, f1 = mx + fd + 1f + v * 0.6f + 3f;
                if (f1 >= b - 1f || !L.Free(f0, f1)) continue;
                dest.Add(new Vector3(mx + fd, L.top + 0.92f, 0f));
                keep.Add(new KeyValuePair<Lane, Vector2>(L, new Vector2(f0, f1)));
                break;
            }
            // 10 m back on this floor (already built there: the lottery mirror's red one does the same)
            if (mx - 10f > L.from + 2f) dest.Add(new Vector3(mx - 10f, L.top + 0.92f, 0f));
            // another floor (above or below), if one runs here with room to land
            float z0 = mx + 0.5f, z1 = mx + 2f + v * 0.7f + 3f;
            foreach (int dl in new[] { -1, 1 })
            {
                int t = L.ln + dl;
                if (t < 0 || t > 2 || lanes[t] == null) continue;
                var T = lanes[t];
                if (!T.Covers(z0 - 1f, z1) || !T.Free(z0, z1)) continue;
                dest.Add(new Vector3(mx + 1.5f, T.top + 0.92f, 0f));
                keep.Add(new KeyValuePair<Lane, Vector2>(T, Land(z0, z1)));
            }
            if (dest.Count < minWays) return x;   // (a "mystery" with one outcome only as the last resort)
            CastleFloorPiece(L.ln, x, after);
            MakeMirror(mx, L.top, CastleMirror.Kind.Mystery, dest[0]);
            lastMirror.destinations = dest.ToArray();
            foreach (var kv in keep) kv.Key.reserved.Add(kv.Value);
            // bots: run in or jump over it, either is fine (no chase escape: nobody knows where it goes)
            int g = NewChoice(2, 0);
            TagOption(g, 1); HintAvoid(mx - v * 0.6f, mx + 0.4f);
            TagOption(g, 2); HintJumpOver(mx - MirrorW * 0.5f, mx + MirrorW * 0.5f, MirrorH);
            TagOption(0, 0);
            Feat(L, new Vector2(x, after));
            CastleSection(L, mx - 1f, mx + 1f);
            return after;
        }

        /// <summary>A blue mirror: running into it moves you to the floor above / below (jump over it to stay).</summary>
        float BlueMirror(Lane L, float x, float b)
        {
            float v = SpeedAt(Dist(x));
            float mx = x + 6f, after = mx + v * 0.8f + 3f;
            float dz0 = mx + 0.5f, dz1 = mx + 2f + v * 0.7f + 3f;
            if (after > b - 1f || !L.Free(x, after)) return x;
            // the other floor: down if there is one below, else up (with three floors, either)
            Lane T = null;
            var down = L.ln > 0 ? lanes[L.ln - 1] : null;
            var upL = L.ln < 2 ? lanes[L.ln + 1] : null;
            if (down != null && upL != null) T = Chance(0.5f) ? down : upL; else T = down ?? upL;
            if (T == null || !T.Covers(dz0 - 1f, dz1)) return x;
            if (!T.Free(dz0, dz1)) return x;
            CastleFloorPiece(L.ln, x, after);
            MakeMirror(mx, L.top, CastleMirror.Kind.Lane, new Vector3(mx + 1.5f, T.top + 0.92f, 0f));
            T.reserved.Add(Land(dz0, dz1));
            int g = NewChoice(2, 0);
            if (T.ln > L.ln) Choices[g].upOption = 1; else Choices[g].downOption = 1;
            TagOption(g, 1); HintAvoid(mx - v * 0.6f, mx + 0.4f);
            TagOption(g, 2); HintJumpOver(mx - MirrorW * 0.5f, mx + MirrorW * 0.5f, MirrorH);
            TagOption(0, 0);
            L.blueUsed = true;
            Feat(L, new Vector2(x, after));
            CastleSection(L, mx - 1f, mx + 1f);
            return after;
        }

        /// <summary>
        /// Two doors: a low one (run in or jump over it) and a tall one you can't avoid. The door with the burning
        /// torch skips the stretch behind them; the other one leads into it (obstacles). Which is which: per run.
        /// </summary>
        float TwoDoors(Lane L, float x, float b)
        {
            float v = SpeedAt(Dist(x));
            float xa = x + v * 0.6f + 2f;
            float xb = xa + 1f + v * 0.9f + 2.5f;
            float xe0 = xb + 1.5f, xe1 = xe0 + R(18f, 24f);
            float end = xe1 + v * 0.6f + 4f;
            if (end > b - 1f || !L.Free(x, end)) return x;
            bool torchA = Chance(0.5f);
            float tall = L.slabAbove ? CastleLaneGap - SlabThick - 0.4f : 6f;
            var exit = new Vector3(xe1 + 1f, L.top + 0.92f, 0f);
            CastleFloorPiece(L.ln, x, xe0);
            float lowH = castleAction ? 1.6f : 1.3f, dw = castleAction ? 1.3f : 1f;   // bigger doors, the low one still jumpable
            MakeDoor(xa, L.top, lowH, torchA, true, torchA ? exit : new Vector3(xe0, L.top + 0.92f, 0f), dw);
            MakeDoor(xb, L.top, tall, !torchA, !torchA, exit, castleAction ? 1.5f : 1f);
            int g = NewChoice(2, torchA ? 1 : 2);
            TagOption(g, 1); HintAvoid(xa - v * 0.6f, xa + dw);
            TagOption(g, 2); HintJumpOver(xa, xa + dw, lowH + 0.05f);
            TagOption(0, 0);
            Feat(L, new Vector2(x, xe0));
            CastleSection(L, xa - 1f, xb + 1f);
            // the long way behind the doors, with obstacles; the shortcut lands just past it
            L.reserved.Add(new Vector2(xe1 - 0.5f, end));
            RunLane(L, xe0, xe1, true);
            CastleFloorPiece(L.ln, xe1, end);
            return end;
        }

        // ---------- boxes: on every floor at the same x ----------

        readonly List<float> boxXs = new List<float>();

        /// <summary>Box spots, planned before the floors are filled (small obstacles keep out of them): about every
        /// 40-55 m, on every floor at that x (where a floor starts or ends: a bit further on).</summary>
        void PlanBoxes(float a, float b)
        {
            boxXs.Clear();
            if (runner == null || boxChance <= 0f) return;
            float x = Mathf.Max(a + 6f, XOf(nextBoxAt)) + R(0f, 3f);
            for (int guard = 0; guard < 80; guard++)
            {
                float v = SpeedAt(Dist(x));
                float z0 = x - v * 0.45f - 2f, z1 = x + v * 0.6f + 1.5f;
                if (z1 > b - 2f) break;
                bool ok = true;
                for (int ln = 0; ln < 3 && ok; ln++)
                {
                    var L = lanes[ln];
                    if (L == null) continue;
                    bool inside = L.Covers(z0 - 1f, z1 + 1f), outside = z1 + 1f < L.from || z0 - 1f > L.to;
                    if (!inside && !outside) ok = false;
                    else if (inside && Lane.Hits(L.reserved, z0, z1)) ok = false;
                }
                if (!ok) { x += 3f; continue; }
                boxXs.Add(x);
                for (int ln = 0; ln < 3; ln++)
                    if (lanes[ln] != null && lanes[ln].Covers(z0, z1))
                        lanes[ln].boxZones.Add(castleNew ? new Vector2(x - v * 0.2f - 1f, x + v * 0.3f + 1f)            // (practice: just the hop into it -
                                                         : new Vector2(x - v * 0.35f - 1.5f, x + v * 0.55f + 1.5f));   //  obstacles may come right before / after)
                nextBoxAt = Dist(x) + (castleAction ? R(20f, 30f) : R(40f, 55f));
                x = XOf(nextBoxAt);
            }
        }

        bool BoxSpotFree(float x, float v)
        {
            float z0 = x - v * 0.45f - 2f, z1 = x + v * 0.6f + 1.5f;
            for (int ln = 0; ln < 3; ln++)
            {
                var L = lanes[ln];
                if (L == null || !L.Covers(z0, z1)) continue;
                if (Lane.Hits(L.feat, z0, z1)) return false;
                if (castleAction && Lane.Hits(L.reserved, z0, z1)) return false;
            }
            return true;
        }

        void PlaceBoxes()
        {
            foreach (float planned in boxXs)
            {
                float x = planned, v = SpeedAt(Dist(x)), tApex;
                // a gadget took this spot on some floor: no box here on any floor (they come at the same x) - the
                // "more action" castle, where gadgets are everywhere, looks for a free spot a few metres either side
                bool taken = !BoxSpotFree(x, v);
                for (float dx = 1.5f; taken && castleAction && dx <= 12f; dx += 1.5f)
                {
                    if (BoxSpotFree(planned + dx, v)) { x = planned + dx; taken = false; }
                    else if (BoxSpotFree(planned - dx, v)) { x = planned - dx; taken = false; }
                }
                if (taken) continue;
                Apex(PlainBoxHold, v, out tApex);
                float takeoff = x - v * tApex;
                for (int ln = 0; ln < 3; ln++)
                {
                    var L = lanes[ln];
                    if (L == null || !L.Covers(x - v * 0.45f - 2f, x + v * 0.6f + 1.5f)) continue;
                    var box = MakeMysteryBox(new Vector2(x, L.top + PlainBoxHeight));
                    TagLane(ln);
                    TagOption(0, 0);
                    AddHint(new BotHint { kind = HintKind.Press, x = takeoff, x2 = takeoff, hold = PlainBoxHold, optional = true, box = box, boxX = takeoff, boxHold = PlainBoxHold });
                }
            }
            boxXs.Clear();
        }

        // ---------- chandelier planning (the same swing and throw maths as the runner) ----------

        static readonly float[] GrabAngles = { -25f, -15f, -5f };

        /// <summary>One moment of a swing: where the runner is, and where a throw from there crosses the target's top
        /// going up (xRise) and coming down (xDown) - NaN if it never does.</summary>
        struct SwingThrow { public Vector2 c; public float xRise, xDown, kick, vx; public bool pumped, forward; public int dir; }
        readonly List<SwingThrow> swingScratch = new List<SwingThrow>();

        /// <summary>The swing of a runner grabbing at angle a0 (degrees) at speed v, with the throw from every moment
        /// (the same swing and throw maths as the runner: Chandelier.Step, the runner's gravity).</summary>
        List<SwingThrow> Swing(Vector2 pivot, float a0, float v, bool up, float tTop, bool swingOnly = false, float omegaSign = 1f)
        {
            swingScratch.Clear();
            var hs = new Chandelier.HangState { theta = a0 * Mathf.Deg2Rad, omega = omegaSign * v / Chandelier.Radius };
            float dt = Time.fixedDeltaTime;
            float gUp = runner.GravityUp, gDown = runner.GravityDown;
            while (!hs.done)
            {
                Chandelier.Step(ref hs, castleAction, gUp, dt);
                float kick = up ? Chandelier.UpKick : runner.jumpVelocity * (hs.pumped && castleAction ? Chandelier.PumpKick : 1f);
                // (the "more action" chandeliers: let go only while tilted forward, and the swing's speed carries on)
                // (practice, `castleNew`: a tap throws the way it leans, back too, or drops you near the bottom)
                float vx = Chandelier.VxFor(castleAction, castleNew, swingOnly, hs.theta, hs.omega, v);
                int dir = Chandelier.DirFor(castleNew, hs.theta);
                var st = new SwingThrow { c = pivot + new Vector2(Mathf.Sin(hs.theta), -Mathf.Cos(hs.theta)) * Chandelier.Radius, xRise = float.NaN, xDown = float.NaN,
                    kick = kick, pumped = hs.pumped, vx = vx, dir = dir, forward = castleNew ? dir > 0 : (!castleAction || hs.theta >= 0f) };
                float x = st.c.x, y = st.c.y, vy = kick, prev = y - 0.9f;
                if (prev >= tTop - 0.03f) st.xRise = x;
                for (int i = 0; i < 300; i++)
                {
                    vy -= (vy < 0f ? gDown : gUp) * 0.01f;
                    y += vy * 0.01f;
                    x += vx * 0.01f;
                    float feet = y - 0.9f;
                    if (float.IsNaN(st.xRise) && vy > 0f && feet >= tTop - 0.03f) st.xRise = x;
                    if (vy < 0f && feet <= tTop && prev > tTop - 0.01f) { st.xDown = x; break; }
                    if (vy < 0f && feet < tTop - 3f) break;
                    prev = feet;
                }
                swingScratch.Add(st);
            }
            return swingScratch;
        }

        /// <summary>Where the slab above should start so the throw from a chandelier at px lands on it: the start with
        /// the most moments to let go, for every usual way of grabbing it (the swing must not hit the slab first).</summary>
        float PlanUp(float px, float top, float v)
        {
            var pivot = new Vector2(px, top + RingHeight + Chandelier.Rope);
            float tTop = top + CastleLaneGap, len = v * 0.9f + 4f;
            var swings = new List<SwingThrow[]>();
            foreach (float a0 in GrabAngles) swings.Add(Swing(pivot, a0, v, true, tTop).ToArray());
            float best = px + v; int bestScore = -1;
            for (float s = px - 1f; s <= px + v * 2.5f; s += 0.25f)
            {
                int score = int.MaxValue;
                foreach (var sw in swings)
                {
                    int n = 0;
                    foreach (var st in sw)
                    {
                        if (st.c.x + 0.3f > s && st.c.y + 0.9f > tTop - SlabThick) break;   // swung into the slab
                        if (!st.forward || float.IsNaN(st.xRise) || float.IsNaN(st.xDown)) continue;
                        if (s >= st.xRise + 0.3f && st.xDown >= s + 0.15f && st.xDown <= s + len - 0.5f) n++;
                    }
                    score = Mathf.Min(score, n);
                }
                if (score > bestScore) { bestScore = score; best = s; }
            }
            return best;
        }

        /// <summary>The widest chasm a chandelier at px still gets you over (6+ moments to let go however you
        /// grabbed it); NaN if none.</summary>
        float PlanAcross(float px, float top, float v, float[] angles = null)
        {
            var pivot = new Vector2(px, top + RingHeight + Chandelier.Rope);
            float far = float.MaxValue;
            var downs = new List<float>();
            float dropLand = float.MinValue;
            foreach (float a0 in angles ?? GrabAngles)
            {
                downs.Clear();
                var sw = Swing(pivot, a0, v, false, top);
                if (castleAction)
                {
                    // the "more action" chandeliers: wherever you let go while tilted forward, you make it across
                    float worst = float.MaxValue; int n = 0;
                    foreach (var st in sw) if (st.forward) { n++; worst = Mathf.Min(worst, float.IsNaN(st.xDown) ? float.MinValue : st.xDown); }
                    if (n < 10 || worst == float.MinValue) return float.NaN;
                    far = Mathf.Min(far, worst - 0.4f);
                }
                else
                {
                    foreach (var st in sw) if (!float.IsNaN(st.xDown)) downs.Add(st.xDown);
                    if (downs.Count < 6) return float.NaN;
                    downs.Sort();
                    far = Mathf.Min(far, downs[downs.Count - 6] - 0.1f);   // the 6th furthest landing
                }
                // holding on too long drops you where the swing is then: that must still be the chasm
                var c = sw[sw.Count - 1].c;
                dropLand = Mathf.Max(dropLand, c.x + 0.3f + v * Mathf.Sqrt(2f * Mathf.Max(0f, c.y - 0.9f - top) / runner.GravityDown));
            }
            return far > dropLand + 0.8f ? far : float.NaN;
        }

        // ---------- what the ghosts stand on ----------

        /// <summary>The top of whatever a runner at (x, feet height y) stands on. Other tracks: GroundTopAt(x, true).</summary>
        public float GhostFloorAt(float x, float y)
        {
            if (!castle) return GroundTopAt(x, true);
            float best = float.NaN;
            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                var go = pieces[i].go;
                if (go == null || pieces[i].endX < x - 1f) continue;
                if (go.name != "Ground" && go.name != "CastleFloor" && go.name != "Bookshelf" && go.name != "CastleWall" && go.name != "CrumbleStone" && go.name != "CastleCube" && go.name != "Pillar") continue;
                var bc = go.GetComponent<BoxCollider2D>();
                if (bc == null) continue;
                Vector2 c = (Vector2)go.transform.position + bc.offset;
                if (x < c.x - bc.size.x * 0.5f || x > c.x + bc.size.x * 0.5f) continue;
                float top = c.y + bc.size.y * 0.5f;
                if (top <= y + 0.1f && (float.IsNaN(best) || top > best)) best = top;
            }
            return best;
        }

        // =====================================================================
        // the castle's pieces (drawn in the castle's stone blue; hazards keep your OBSTACLES colours)
        // =====================================================================

        // While a floor is being filled its pieces are only collected, then built merged: every seam between two
        // colliders is a spot where a runner can get bumped off the ground for a moment (and miss a jump).
        readonly List<Vector2> pendingFloor = new List<Vector2>();
        int pendingLane = -1;

        void CastleFloorPiece(int ln, float a, float b)
        {
            if (b - a < 0.01f) return;
            if (pendingLane == ln)
            {
                int n = pendingFloor.Count;
                if (n > 0 && Mathf.Abs(pendingFloor[n - 1].y - a) < 0.001f) pendingFloor[n - 1] = new Vector2(pendingFloor[n - 1].x, b);
                else pendingFloor.Add(new Vector2(a, b));
                return;
            }
            BuildFloorPiece(ln, a, b);
        }

        void FlushFloor()
        {
            int ln = pendingLane;
            pendingLane = -1;
            foreach (var f in pendingFloor) BuildFloorPiece(ln, f.x, f.y);
            pendingFloor.Clear();
        }

        void BuildFloorPiece(int ln, float a, float b)
        {
            float top = LaneTop(ln);
            if (ln == 0) MakeStone("Ground", a, b, top, KillY - 4f, 4, CastleLook.Edge);
            else MakeStone("CastleFloor", a, b, top, top - SlabThick, 2, CastleLook.Edge).AddComponent<CastleSlab>();
        }

        /// <summary>A block of castle stone: dark fill, a glowing outline and brick courses under its top.</summary>
        GameObject MakeStone(string name, float left, float right, float top, float bottom, int rows, Color edge)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            float w = right - left, h = top - bottom;
            var center = new Vector2(left + w * 0.5f, bottom + h * 0.5f);
            go.transform.position = center;
            var col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(w, h);
            NeonDraw.Fill(go.transform, "Fill", Vector2.zero, new Vector2(w, h), CastleLook.Fill, 0);
            // the walking surface glows; the sides and bottom are dim, so pieces side by side show no seam
            NeonDraw.Line(go.transform, "Top", NeonDraw.Hdr(edge, groundGlow), lineWidth, false, new[] { new Vector3(-w * 0.5f, h * 0.5f), new Vector3(w * 0.5f, h * 0.5f) }, 5);
            NeonDraw.Line(go.transform, "Sides", NeonDraw.Hdr(CastleLook.Stone, 0.9f, 0.6f), lineWidth * 0.6f, false,
                new[] { new Vector3(-w * 0.5f, h * 0.5f), new Vector3(-w * 0.5f, -h * 0.5f), new Vector3(w * 0.5f, -h * 0.5f), new Vector3(w * 0.5f, h * 0.5f) }, 4);
            // brick courses (joints on world metres, so pieces side by side line up), fading with depth
            const float course = 0.4f;
            for (int row = 0; row < rows; row++)
            {
                float y0 = top - (row + 1) * course;
                if (y0 < bottom + 0.05f) break;
                var pts = new List<Vector3>();
                pts.Add(new Vector3(left, y0) - (Vector3)center);
                float off = row % 2 == 0 ? 0f : 0.5f;
                for (float jx = Mathf.Floor(left) + off; jx < right; jx += 1f)
                {
                    if (jx <= left + 0.05f) continue;
                    pts.Add(new Vector3(jx, y0) - (Vector3)center);
                    pts.Add(new Vector3(jx, y0 + course) - (Vector3)center);
                    pts.Add(new Vector3(jx, y0) - (Vector3)center);
                }
                pts.Add(new Vector3(right, y0) - (Vector3)center);
                NeonDraw.Line(go.transform, "Bricks", NeonDraw.Hdr(CastleLook.Stone, Mathf.Lerp(1.1f, 0.5f, row / 4f), 0.75f), 0.035f, false, pts.ToArray(), 2);
            }
            Track(go, right);
            return go;
        }

        /// <summary>The gap e0..e1: a spike pit (ground floor), a spiked trough hanging in the slab, or a plain hole.</summary>
        void MakePit(Lane L, float e0, float e1, bool spikes)
        {
            if (!spikes) return;
            float w = e1 - e0;
            int count = castleAction ? Mathf.Max(1, Mathf.CeilToInt(w / 0.6f)) : Mathf.Max(1, Mathf.FloorToInt(w / 0.6f));   // (wall to wall: no safe pocket at the ends)
            float sx = e0 + (w - count * 0.6f) * 0.5f;
            if (L.ln == 0)
            {
                MakeStone("PitFloor", e0, e1, L.top - 2.6f, KillY - 4f, 1, CastleLook.Stone);
                MakeSpikes(sx, L.top - 2.6f, count);
            }
            else
            {
                // shallow, so a full jump on the floor below never touches it
                MakeStone("Trough", e0, e1, L.top - 1.4f, L.top - 1.8f, 0, CastleLook.Stone).AddComponent<CastleSlab>();
                MakeSpikes(sx, L.top - 1.4f, count);
            }
        }

        void MakeBook(float x, float top)
        {
            var go = new GameObject("MagicBook");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(x + 0.4f * S, top, 0f);
            go.transform.localScale = new Vector3(S, S, 1f);   // (the hit box grows with it)
            Color violet = NeonDraw.Hdr(CastleLook.Violet, 2.2f), edge = NeonDraw.Hdr(CastleLook.Edge, 2f);
            NeonDraw.Fill(go.transform, "Cover", new Vector2(0f, 0.07f), new Vector2(0.72f, 0.14f), new Color(0.12f, 0.06f, 0.3f, 1f), 4);
            NeonDraw.Line(go.transform, "Edge", violet, 0.05f, true, NeonDraw.RectPoints(new Vector2(0f, 0.07f), new Vector2(0.72f, 0.14f)), 6);
            var pages = new GameObject("Pages").transform;
            pages.SetParent(go.transform, false);
            pages.localPosition = new Vector3(0f, 0.14f, 0f);
            // the book lies open: two pages rising from the spine, a rune glowing over it
            NeonDraw.Line(pages, "Page", edge, 0.04f, false, new[] { new Vector3(-0.34f, 0.02f), new Vector3(-0.12f, 0.14f), new Vector3(0f, 0.04f), new Vector3(0.12f, 0.14f), new Vector3(0.34f, 0.02f) }, 6);
            NeonDraw.Line(go.transform, "Rune", NeonDraw.Hdr(CastleLook.Lucky, 2f, 0.9f), 0.035f, true,
                new[] { new Vector3(0f, 0.45f), new Vector3(0.1f, 0.55f), new Vector3(0f, 0.65f), new Vector3(-0.1f, 0.55f) }, 6);
            var sparks = Particles.DarkFlames(go.transform, new Vector3(0f, 0.3f, 0f), 4f, new Vector3(0.5f, 0.1f, 0.01f), 0.6f, 0.12f, 5);
            var m = sparks.main; m.startColor = new ParticleSystem.MinMaxGradient(CastleLook.Lucky, CastleLook.Violet);
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(0.65f, 0.35f);
            col.offset = new Vector2(0f, 0.17f);
            go.AddComponent<MagicBook>();
            Track(go, x + 0.8f * S);
        }

        void MakeIllusionWall(float x, float w, float h, float top)
        {
            var go = new GameObject("IllusionWall");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(x + w * 0.5f, top + h * 0.5f, 0f);
            Color edge = NeonDraw.Hdr(CastleLook.Edge, groundGlow);
            NeonDraw.Line(go.transform, "Outline", edge, lineWidth, true, NeonDraw.RectPoints(Vector2.zero, new Vector2(w, h)), 5);
            for (int row = 1; row * 0.4f < h; row++)
            {
                float y = -h * 0.5f + row * 0.4f;
                NeonDraw.Line(go.transform, "Bricks", NeonDraw.Hdr(CastleLook.Stone, 0.9f, 0.7f), 0.035f, false, new[] { new Vector3(-w * 0.5f, y), new Vector3(w * 0.5f, y) }, 4);
            }
            var sp = Particles.DarkFlames(go.transform, Vector3.zero, 6f, new Vector3(w, h, 0.01f), 0.2f, 0.1f, 6);
            var m = sp.main; m.startColor = new ParticleSystem.MinMaxGradient(Color.white, CastleLook.Edge);
            go.AddComponent<Shimmer>();
            Track(go, x + w);
        }

        void MakeBats(float x0, float x1, float top)
        {
            var go = new GameObject("Bats");
            go.transform.SetParent(transform, false);
            float w = x1 - x0;
            // the swarm's bottom stays just above a running runner's head; bigger swarms grow upwards
            go.transform.position = new Vector3(x0 + w * 0.5f, top + 2.3f + 0.45f * S, 0f);
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(w, 0.9f * S);
            go.AddComponent<Hazard>();
            Color c = NeonDraw.Hdr(hazardColor, hazardGlow);
            int n = Mathf.Max(3, Mathf.RoundToInt(w * 1.4f));
            for (int i = 0; i < n; i++)
            {
                var bat = new GameObject("Bat").transform;
                bat.SetParent(go.transform, false);
                bat.localPosition = new Vector3(-w * 0.5f + (i + 0.5f) * w / n + R(-0.15f, 0.15f), R(-0.25f, 0.25f) * S, 0f);
                bat.localScale = new Vector3(S, S, 1f);
                NeonDraw.Line(bat, "Wings", c, 0.05f, false, new[] { new Vector3(-0.3f, 0.1f), new Vector3(-0.18f, 0f), new Vector3(-0.08f, 0.06f), new Vector3(0f, -0.04f),
                    new Vector3(0.08f, 0.06f), new Vector3(0.18f, 0f), new Vector3(0.3f, 0.1f) }, 7);
                bat.gameObject.AddComponent<BatFlap>().phase = R(0f, 6f);
            }
            Track(go, x1);
        }

        /// <summary>A barrel / cannonball rolling at you (or, with `lift`, a fireball flying at that height).</summary>
        CastleBarrel MakeBarrel(float a0, float a1, float top, bool cannon, float phase, float r, float speed, float lift)
        {
            var go = new GameObject(lift > 0f ? "Fireball" : "Barrel");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(a1, top + (lift > 0f ? lift : r), 0f);
            var body = new GameObject("Body").transform;
            body.SetParent(go.transform, false);
            Color rim = NeonDraw.Hdr(lift > 0f ? new Color(1f, 0.5f, 0.15f) : hazardColor, hazardGlow);
            NeonDraw.Fill(body, "Fill", Vector2.zero, new Vector2(r * 1.4f, r * 1.4f), cannon ? new Color(0.05f, 0.05f, 0.08f, 1f) : new Color(0.25f, 0.13f, 0.06f, 1f), 6);
            NeonDraw.Line(body, "Rim", rim, 0.06f, true, NeonDraw.CirclePoints(Vector2.zero, r, 18), 7);
            if (cannon) NeonDraw.Line(body, "Shine", NeonDraw.Hdr(Color.white, 1.4f, 0.8f), 0.04f, false, new[] { new Vector3(-r * 0.5f, r * 0.3f), new Vector3(-r * 0.25f, r * 0.6f) }, 7);
            else
            {
                Color wood = NeonDraw.Hdr(CastleLook.Wood, 1.8f);
                NeonDraw.Line(body, "Stave", wood, 0.04f, false, new[] { new Vector3(-r * 0.95f, r * 0.3f), new Vector3(r * 0.95f, r * 0.3f) }, 7);
                NeonDraw.Line(body, "Stave", wood, 0.04f, false, new[] { new Vector3(-r * 0.95f, -r * 0.3f), new Vector3(r * 0.95f, -r * 0.3f) }, 7);
            }
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = r * 0.85f;
            go.AddComponent<Hazard>();
            var b = go.AddComponent<CastleBarrel>();
            b.x0 = a0; b.x1 = a1; b.floorY = top; b.radius = r; b.speed = speed; b.phase = phase; b.cannonball = cannon; b.lift = lift;
            b.skipNotSpare = castleNew;   // (practice: never a ball that passes through you)
            Track(go, a1);
            return b;
        }

        /// <summary>The magic swirl the barrels roll out of.</summary>
        void MakeBarrelPortal(float x, float top)
        {
            var go = new GameObject("BarrelPortal");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(x + 0.6f, top + 0.6f, 0f);
            NeonDraw.Line(go.transform, "Swirl", NeonDraw.Hdr(CastleLook.Violet, 2.2f, 0.9f), 0.06f, true, Ellipse(Vector2.zero, 0.35f, 0.6f), 4);
            var f = Particles.DarkFlames(go.transform, Vector3.zero, 12f, new Vector3(0.3f, 0.6f, 0.01f), 0.4f, 0.22f, 3);
            var m = f.main; m.startColor = new ParticleSystem.MinMaxGradient(CastleLook.Violet, CastleLook.Edge);
            Track(go, x + 1f);
        }

        float MirrorH { get { return castleAction ? 1.85f : 1.3f; } }
        float MirrorW { get { return castleAction ? 1.0f : 0.6f; } }

        CastleMirror lastMirror;

        void MakeMirror(float mx, float top, CastleMirror.Kind kind, Vector3 destination)
        {
            var go = new GameObject("Mirror");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(mx, top, 0f);
            Color glass = kind == CastleMirror.Kind.Lane ? CastleLook.Mirror : kind == CastleMirror.Kind.Forward ? CastleLook.Lucky
                        : kind == CastleMirror.Kind.Mystery ? CastleLook.Mystery : CastleLook.Unlucky;
            float k = MirrorH / 1.3f, cy = 0.72f * k;   // the "more action" castle: about the runner's size, still low enough to jump
            NeonDraw.Line(go.transform, "Frame", NeonDraw.Hdr(CastleLook.Gold, 2f), 0.07f, true, Ellipse(new Vector2(0f, cy), 0.32f * k * 1.15f, 0.52f * k), 6);
            NeonDraw.Line(go.transform, "Stand", NeonDraw.Hdr(CastleLook.Gold, 1.6f), 0.06f, false, new[] { new Vector3(-0.25f * k, 0f), new Vector3(0f, 0.2f * k), new Vector3(0.25f * k, 0f) }, 6);
            bool mystery = kind == CastleMirror.Kind.Mystery;   // dimmer glass so its gold "?" shows through the glow
            NeonDraw.Line(go.transform, "Glass", NeonDraw.Hdr(glass, mystery ? 1.1f : 2.2f, mystery ? 0.55f : 0.7f), 0.3f * k, true, Ellipse(new Vector2(0f, cy), 0.15f * k * 1.15f, 0.34f * k), 5);
            var sp = Particles.DarkFlames(go.transform, new Vector3(0f, 0.75f * k, 0f), 6f * k, new Vector3(0.5f * k, 0.9f * k, 0.01f), 0.3f, 0.12f, 6);
            var m = sp.main; m.startColor = new ParticleSystem.MinMaxGradient(glass, Color.white);
            if (kind == CastleMirror.Kind.Mystery)
            {
                // a question mark on the glass: nobody knows where this one sends you
                float q = 0.22f * k;
                NeonDraw.Line(go.transform, "Q", NeonDraw.Hdr(CastleLook.Gold, 2.2f), 0.07f * k, false, new[]
                {
                    new Vector3(-q * 0.7f, cy + q * 0.9f), new Vector3(-q * 0.2f, cy + q * 1.35f), new Vector3(q * 0.55f, cy + q * 1.1f),
                    new Vector3(q * 0.6f, cy + q * 0.45f), new Vector3(0f, cy + q * 0.05f), new Vector3(0f, cy - q * 0.4f),
                }, 7);
                NeonDraw.Line(go.transform, "Dot", NeonDraw.Hdr(CastleLook.Gold, 2.2f), 0.09f * k, false, new[] { new Vector3(0f, cy - q * 0.85f), new Vector3(0f, cy - q * 1.0f) }, 7);
            }
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(MirrorW - 0.1f, MirrorH - 0.05f);
            col.offset = new Vector2(0f, MirrorH * 0.5f);
            var mir = go.AddComponent<CastleMirror>();
            mir.kind = kind;
            mir.destination = destination;
            mir.givesEffect = castleAction;
            lastMirror = mir;
            Track(go, mx + 0.5f);
        }

        /// <summary>A pointed castle door (h tall). A portal when `portal` (to `destination`); `torch` = it burns above it.</summary>
        void MakeDoor(float x, float top, float h, bool torch, bool portal, Vector3 destination, float w = 1f)
        {
            var go = new GameObject(h < 2f ? "CastleDoorLow" : "CastleDoorTall");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(x + w * 0.5f, top, 0f);
            float hw = w * 0.5f;
            float spring = h - Mathf.Min(0.5f, h * 0.3f);
            var arch = new[] { new Vector3(-hw, 0f), new Vector3(-hw, spring), new Vector3(-hw * 0.6f, h - 0.12f), new Vector3(0f, h), new Vector3(hw * 0.6f, h - 0.12f), new Vector3(hw, spring), new Vector3(hw, 0f) };
            NeonDraw.Fill(go.transform, "Dark", new Vector2(0f, spring * 0.5f), new Vector2(hw * 2f, spring), portal ? new Color(0.1f, 0.05f, 0.25f, 0.9f) : new Color(0.02f, 0.02f, 0.05f, 0.9f), 2);
            NeonDraw.Line(go.transform, "Arch", NeonDraw.Hdr(CastleLook.Wood, 1.8f), 0.08f, false, arch, 6);
            // the torch above: burning over the shortcut, cold over the other
            NeonDraw.Line(go.transform, "Bracket", NeonDraw.Hdr(CastleLook.Stone, 1.4f), 0.05f, false, new[] { new Vector3(0f, h + 0.15f), new Vector3(0f, h + 0.45f), new Vector3(-0.15f, h + 0.6f), new Vector3(0.15f, h + 0.6f), new Vector3(0f, h + 0.45f) }, 6);
            if (torch) CastleLook.Flames(go.transform, new Vector3(0f, h + 0.8f, 0f), 14f, 0.12f, 7, true);
            if (portal)
            {
                var col = go.AddComponent<BoxCollider2D>();
                col.isTrigger = true;
                col.size = new Vector2(w - 0.3f, h);
                col.offset = new Vector2(0f, h * 0.5f);
                var door = go.AddComponent<CastleDoor>();
                door.destination = destination;
                door.shortcut = torch;
            }
            Track(go, x + w);
        }

        void MakeLeverShelf(float lx, float sx, float sw, float sh, float top)
        {
            // the bookshelf: solid until the lever opens it for you
            var shelf = new GameObject("Bookshelf");
            shelf.transform.SetParent(transform, false);
            shelf.transform.position = new Vector3(sx + sw * 0.5f, top + sh * 0.5f, 0f);
            var shelfCol = shelf.AddComponent<BoxCollider2D>();
            shelfCol.size = new Vector2(sw, sh);
            var door = new GameObject("Door").transform;
            door.SetParent(shelf.transform, false);
            door.localPosition = new Vector3(-sw * 0.5f, 0f, 0f);   // the hinge on its left: it swings shut / open
            Color wood = NeonDraw.Hdr(CastleLook.Wood, 1.8f);
            NeonDraw.Fill(door, "Fill", new Vector2(sw * 0.5f, 0f), new Vector2(sw, sh), new Color(0.12f, 0.07f, 0.04f, 1f), 1);
            NeonDraw.Line(door, "Frame", wood, lineWidth, true, NeonDraw.RectPoints(new Vector2(sw * 0.5f, 0f), new Vector2(sw, sh)), 5);
            var bookColors = new[] { CastleLook.Violet, CastleLook.Edge, CastleLook.Unlucky, CastleLook.Lucky, CastleLook.Gold };
            for (int s = 0; s < 3; s++)
            {
                float y = -sh * 0.5f + (s + 1) * sh / 3f;
                NeonDraw.Line(door, "Shelf", wood, 0.04f, false, new[] { new Vector3(0.05f, y), new Vector3(sw - 0.05f, y) }, 5);
                for (float bx = 0.2f; bx < sw - 0.15f; bx += 0.17f)
                {
                    float bh = R(0.3f, 0.5f);
                    NeonDraw.Line(door, "Book", NeonDraw.Hdr(bookColors[rng.Next(bookColors.Length)], 1.4f, 0.85f), 0.07f, false, new[] { new Vector3(bx, y - sh / 3f + 0.06f), new Vector3(bx, y - sh / 3f + 0.06f + bh) }, 4);
                }
            }
            Track(shelf, sx + sw);

            // the torch lever on the wall, at head height plus a little: only a hop reaches it
            var lever = new GameObject("Lever");
            lever.transform.SetParent(transform, false);
            lever.transform.position = new Vector3(lx, top + 2.75f, 0f);
            lever.transform.localScale = new Vector3(S, S, 1f);   // bigger lever and torch (its bottom stays above your head)
            NeonDraw.Line(lever.transform, "Plate", NeonDraw.Hdr(CastleLook.Stone, 1.4f), 0.05f, true, NeonDraw.RectPoints(Vector2.zero, new Vector2(0.3f, 0.4f)), 5);
            var handle = new GameObject("Handle").transform;
            handle.SetParent(lever.transform, false);
            handle.localRotation = Quaternion.Euler(0f, 0f, 30f);
            NeonDraw.Line(handle, "Stick", NeonDraw.Hdr(CastleLook.Wood, 1.8f), 0.07f, false, new[] { Vector3.zero, new Vector3(0f, 0.5f) }, 6);
            CastleLook.Flames(handle, new Vector3(0f, 0.6f, 0f), 12f, 0.1f, 7);
            // a faint line along the wall to the shelf it opens
            NeonDraw.Line(lever.transform, "Link", NeonDraw.Hdr(CastleLook.Edge, 0.7f, 0.4f), 0.03f, false, new[] { new Vector3(0.15f, 0f), new Vector3((sx - lx) / S, 0f), new Vector3((sx - lx) / S, (sh - 2.75f) / S) }, 3);
            var col = lever.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = castleAction ? 0.4f : 0.45f;   // x1.5 with the scale: 0.6 m, its bottom still 0.3 m above your head
            var sw2 = lever.AddComponent<CastleLever>();
            sw2.Id = switchId++;
            sw2.shelf = shelfCol;
            sw2.shelfDoor = door;
            sw2.handle = handle;
            Track(lever, sx + sw);
        }

        Chandelier MakeChandelier(float px, float top, bool up, float tFrom, float tTo, float tTop)
        {
            var go = new GameObject("Chandelier");
            go.transform.SetParent(transform, false);
            var pivot = new Vector2(px, top + RingHeight + Chandelier.Rope);
            go.transform.position = pivot;
            Color ring = NeonDraw.Hdr(up ? CastleLook.Edge : CastleLook.Gold, 2.2f), iron = NeonDraw.Hdr(CastleLook.Stone, 1.4f);
            NeonDraw.Line(go.transform, "Bracket", iron, 0.07f, false, new[] { new Vector3(-0.4f, 0.15f), new Vector3(0.4f, 0.15f), new Vector3(0f, 0.15f), new Vector3(0f, 0f) }, 6);
            var swing = new GameObject("Swing").transform;
            swing.SetParent(go.transform, false);
            NeonDraw.Line(swing, "Rope", NeonDraw.Hdr(CastleLook.Wood, 1.5f), 0.05f, false, new[] { Vector3.zero, new Vector3(0f, -Chandelier.Rope + 0.1f) }, 6);
            NeonDraw.Line(swing, "Ring", ring, 0.07f * S, true, Ellipse(new Vector2(0f, -Chandelier.Rope), 0.7f * S, 0.14f * S), 7);
            for (int c = -1; c <= 1; c++)
            {
                NeonDraw.Line(swing, "Candle", NeonDraw.Hdr(Color.white, 1f, 0.8f), 0.05f, false, new[] { new Vector3(c * 0.5f * S, -Chandelier.Rope), new Vector3(c * 0.5f * S, -Chandelier.Rope + 0.25f * S) }, 7);
                var f = CastleLook.Flames(swing, new Vector3(c * 0.5f * S, -Chandelier.Rope + 0.35f * S, 0f), 6f, 0.05f * S, 8, !up);
                var m = f.main; m.simulationSpace = ParticleSystemSimulationSpace.Local;
            }
            if (up)   // UP chandeliers carry two arrows on the rope: it throws you to the floor above
                for (int k = 0; k < 2; k++)
                {
                    float y = -1f - k * 0.6f;
                    NeonDraw.Line(swing, "Up", ring, 0.06f, false, new[] { new Vector3(-0.22f, y - 0.18f), new Vector3(0f, y), new Vector3(0.22f, y - 0.18f) }, 7);
                }
            var ch = go.AddComponent<Chandelier>();
            ch.Id = switchId++;   // (built in the same order on every machine: the network names it by this)
            ch.up = up;
            ch.pump = castleAction;
            ch.tilt = castleNew;
            ch.pivot = pivot;
            ch.floorTop = top;
            ch.targetFrom = tFrom; ch.targetTo = tTo; ch.targetTop = tTop;
            Track(go, px + 5f);
            return ch;
        }

        /// <summary>The castle finish: two stone towers with battlements either side of the gate.</summary>
        void CastleGate(Transform t, float gateH)
        {
            Color edge = NeonDraw.Hdr(CastleLook.Edge, 2f);
            for (int side = -1; side <= 1; side += 2)
            {
                float x0 = side * 1.3f, x1 = side * 2.7f, h = gateH + 2.4f;
                float l = Mathf.Min(x0, x1), r = Mathf.Max(x0, x1);
                NeonDraw.Fill(t, "Tower", new Vector2((l + r) * 0.5f, h * 0.5f), new Vector2(r - l, h), CastleLook.Fill, 1);
                var pts = new List<Vector3> { new Vector3(l, 0f), new Vector3(l, h) };
                for (int k = 0; k < 4; k++)   // battlements
                {
                    float a = l + k * (r - l) / 4f, b = a + (r - l) / 8f;
                    pts.Add(new Vector3(a, h + 0.35f)); pts.Add(new Vector3(b, h + 0.35f)); pts.Add(new Vector3(b, h)); pts.Add(new Vector3(a + (r - l) / 4f, h));
                }
                pts.Add(new Vector3(r, 0f));
                NeonDraw.Line(t, "TowerEdge", edge, 0.07f, false, pts.ToArray(), 8);
                for (int k = 1; k < 3; k++)   // narrow windows with a flame
                {
                    float wy = h * k / 3f;
                    NeonDraw.Line(t, "Slit", NeonDraw.Hdr(CastleLook.Edge, 1.4f), 0.05f, false, new[] { new Vector3((l + r) * 0.5f, wy - 0.4f), new Vector3((l + r) * 0.5f, wy + 0.4f) }, 8);
                }
                CastleLook.Flames(t, new Vector3((l + r) * 0.5f, h + 0.6f, 0f), 14f, 0.15f, 9);
            }
        }

        static Vector3[] Ellipse(Vector2 c, float rx, float ry)
        {
            var p = new Vector3[18];
            for (int i = 0; i < p.Length; i++) { float a = i * Mathf.PI * 2f / p.Length; p[i] = new Vector3(c.x + Mathf.Cos(a) * rx, c.y + Mathf.Sin(a) * ry); }
            return p;
        }
    }
}
