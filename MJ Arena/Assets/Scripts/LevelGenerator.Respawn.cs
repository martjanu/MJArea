using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    // Second life: where a runner comes back after a crash.
    public partial class LevelGenerator
    {
        /// <summary>
        /// Second life: where to come back after dying at deathX - about a second of running before the
        /// obstacle that killed you, on clear flat ground, so it can be done again (a door: before its button).
        /// </summary>
        public bool RespawnSpotFor(float deathX, out Vector3 spot)
        {
            spot = Vector3.zero;
            float v = SpeedAt(Dist(deathX));
            int idx = -1;
            for (int i = sections.Count - 1; i >= 0; i--) if (sections[i].start <= deathX + 0.5f) { idx = i; break; }

            // inside a gadget section (button + door, speed pad + gap, orbs...): back to before the whole thing
            if (idx >= 0 && deathX <= sections[idx].end + 1f) return SpotBefore(sections[idx].start, FloorBefore(idx), v, out spot);

            // on a flat run: walk back to where the clear ground before this obstacle ends
            float x = deathX;
            int guard = 0;
            while (guard++ < 200 && !ClearSpot(x)) x -= 0.25f;         // out of the obstacle
            if (guard >= 200) return false;
            float obstacleStart = x + 0.25f;
            // Never back inside the gadget section we came out of: it needs its whole run-up (coming back
            // between a speed pad and its gap, without the boost, means falling in again).
            float floor = idx >= 0 ? sections[idx].end + 0.3f : obstacleStart - 40f;
            if (SpotBefore(obstacleStart, floor, v, out spot)) return true;
            // no room on this short run: back to before that whole section instead
            return idx >= 0 && SpotBefore(sections[idx].start, FloorBefore(idx), v, out spot);
        }

        /// <summary>
        /// Second life on the castle: back on the floor we last stood on (not always the ground floor - from an upper
        /// floor that put you among the ground floor's hazards), about a second before where we died, on plain floor
        /// with nothing solid or dangerous around and no moving hazard reaching us in the first moment.
        /// </summary>
        public bool CastleRespawnSpot(float deathX, float floorTop, out Vector3 spot)
        {
            spot = Vector3.zero;
            if (!castle || float.IsNaN(floorTop)) return false;
            float v = SpeedAt(Dist(deathX)), clear = Mathf.Max(3.5f, v * 0.45f);   // (a dense castle floor has few long empty stretches)
            // about a second back, further back if need be; then (just after a floor begins) closer, but still
            // 0.6 s of running before where we died (time to see it and jump)
            var tries = new List<float>();
            for (float cx = deathX - v; cx > deathX - v * 4f - 10f; cx -= 0.5f) tries.Add(cx);
            for (float cx = deathX - v + 0.5f; cx <= deathX - Mathf.Max(3f, v * 0.75f); cx += 0.5f) tries.Add(cx);
            foreach (float cx in tries)
            {
                bool flat = true;
                for (float dx = -1f; dx <= clear && flat; dx += 0.5f) flat = PlainFloorAt(cx + dx, floorTop);
                if (!flat) continue;
                if (BlockedAt(new Rect(cx - 1f, floorTop + 0.05f, clear + 1f, 2.6f), true)) continue;   // (a box there is fine)
                if (MovingHazardNear(cx - 2f, cx + clear, floorTop)) continue;
                spot = new Vector3(cx, floorTop + 0.92f, 0f);
                return true;
            }
            return false;
        }

        /// <summary>Plain castle floor (not a crumbling stone, a cube or a wall) with its top at `top` under x?</summary>
        bool PlainFloorAt(float x, float top)
        {
            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                var go = pieces[i].go;
                if (go == null || pieces[i].endX < x - 1f || pieces[i].x > x + 40f) continue;
                if (go.name != "Ground" && go.name != "CastleFloor") continue;
                var bc = go.GetComponent<BoxCollider2D>();
                if (bc == null) continue;
                Vector2 c = (Vector2)go.transform.position + bc.offset;
                if (x < c.x - bc.size.x * 0.5f || x > c.x + bc.size.x * 0.5f) continue;
                if (Mathf.Abs(c.y + bc.size.y * 0.5f - top) < 0.05f) return true;
            }
            return false;
        }

        /// <summary>Does a moving hazard (axe, crusher, stones, rhythmic spikes, barrels / fireballs) work on this floor
        /// between x0 and x1?</summary>
        static bool MovingHazardNear(float x0, float x1, float top)
        {
            foreach (var h in TimedHazards.All)
                if (h != null && Mathf.Abs(h.FloorY - top) < 0.6f && h.ToX > x0 && h.FromX < x1) return true;
            foreach (var b in CastleBarrel.All)
                if (b != null && Mathf.Abs(b.floorY - top) < 0.6f && b.x1 + 1f > x0 && b.x0 - 1f < x1) return true;
            return false;
        }

        /// <summary>Where a runner may come back to before section idx: just after the section before it.</summary>
        float FloorBefore(int idx)
        {
            return idx > 0 ? sections[idx - 1].end + 0.3f : sections[idx].start - 40f;
        }

        /// <summary>A clear spot about a second before obstacleStart, never behind floor.</summary>
        bool SpotBefore(float obstacleStart, float floor, float v, out Vector3 spot)
        {
            spot = Vector3.zero;
            float want = obstacleStart - v * 1f;
            // the clear spot nearest to `want` - a bit further back is fine, closer to the obstacle costs double
            float bestX = float.NaN, bestCost = float.MaxValue;
            for (float dx = 0f; dx <= v * 1.5f; dx += 0.25f)
            {
                float cx = want - dx;
                if (cx < floor) break;
                if (ClearSpot(cx)) { bestX = cx; bestCost = dx; break; }
            }
            for (float cx = Mathf.Max(want + 0.25f, floor); cx <= obstacleStart - 0.5f; cx += 0.25f)
            {
                float cost = (cx - want) * 2f;
                if (cost >= bestCost) break;
                if (ClearSpot(cx)) { bestX = cx; bestCost = cost; break; }
            }
            if (float.IsNaN(bestX)) return false;
            spot = new Vector3(bestX, GroundTopAt(bestX) + 0.92f, 0f);
            return true;
        }
    }
}
