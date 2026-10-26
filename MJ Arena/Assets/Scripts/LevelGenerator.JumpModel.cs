using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    // The jump model: where a jump with a given hold lands and whether its path is clear.
    public partial class LevelGenerator
    {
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
    }
}
