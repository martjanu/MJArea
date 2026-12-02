using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    // Mystery box placement.
    public partial class LevelGenerator
    {
        // =====================================================================
        // Mystery boxes: high risk, high value. Never on the safe line - grabbing one takes
        // a riskier jump (a full jump where a hop is enough, or a late take-off).
        // =====================================================================

        // tuned in code (not saved in the scene), so changes here always apply
        [System.NonSerialized] public float boxChance = 1f;   // 0 = no boxes (tests)
        [System.NonSerialized] public float boxFromDistance = 40f;
        [System.NonSerialized] public Color boxColor = new Color(0.95f, 0.55f, 1f);

        int marathonBoxes;
        bool galaxyLook;   // MARATHON: boxes placed so far - every other one is low (run through it), the rest high (jump)
        float nextBoxAt;   // track distance from which the next box may go (one every ~40-60 m)
        /// <summary>On the flat home straight (from FlatFromDistance) a box comes every this many metres.</summary>
        public const float StraightBoxSpacing = 25f;

        /// <summary>Places the next box between x0 and x1 if one is due. True if it placed one.</summary>
        bool TryPlaceBox(float x0, float x1)
        {
            if (runner == null || boxChance <= 0f || Dist(x1) < nextBoxAt) return false;
            float from = Mathf.Max(x0, XOf(nextBoxAt));
            float placedX;
            if (IsMarathon)
            {
                // developer 2026-12-01: low and high boxes take turns - a low one is picked up running, a high one costs a jump
                // GALAXY RUN (developer 2026-12-01): low or high at random (seeded, the same for all) - you guess where the
                // next one is, and at a high speed you barely see it coming
                bool low = Chance(0.5f);
                if (!PlaceLowBox(from, x1, out placedX, low ? LowBoxHeight : LowBoxHeight + RunnerController.GalaxyLaneLift)) return false;
                marathonBoxes++;
                nextBoxAt = Dist(placedX) + MarathonBoxSpacing;
                return true;
            }
            bool risky = Chance(0.5f);
            bool ok = risky ? (PlaceRiskyBox(from, x1, out placedX) || PlacePlainBox(from, x1, out placedX))
                            : (PlacePlainBox(from, x1, out placedX) || PlaceRiskyBox(from, x1, out placedX));
            if (!ok) return false;
            if (Dist(placedX) >= FlatFromDistance) nextBoxAt = Dist(placedX) + StraightBoxSpacing;
            else nextBoxAt = Dist(placedX) + R(26f, 40f);   // + the wait for a fitting spot -> ~40-60 m apart
            return true;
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
            // the home straight keeps an even 25 m rhythm; elsewhere a little random offset
            float start = Dist(x0) >= FlatFromDistance ? x0 : x0 + R(0f, 2f);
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

        const float LowBoxHeight = 0.95f;   // its centre above the ground: a running stickman runs through it

        /// <summary>MARATHON: a box at running height - you pick it up without jumping.</summary>
        bool PlaceLowBox(float x0, float x1, out float placedX, float height)
        {
            placedX = 0f;
            for (float x = x0; x <= x1; x += 0.75f)
            {
                float gTop = GroundTopAt(x);
                if (float.IsNaN(gTop)) continue;
                var pos = new Vector2(x, gTop + height);
                if (BlockedAt(new Rect(pos.x - 0.6f, pos.y - 0.6f, 1.2f, 1.2f))) continue;
                MakeMysteryBox(pos);
                placedX = x;
                return true;
            }
            return false;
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
    }
}
