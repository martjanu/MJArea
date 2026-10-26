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
    }
}
