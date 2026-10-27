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
