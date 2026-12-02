using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    // Flat runs between sections and the small obstacles that decorate them.
    public partial class LevelGenerator
    {
        void BuildRun(float length, bool decorate)
        {
            float left = cursorX, right = cursorX + length, top = GroundTop;
            if (castle) CastleFloorPiece(0, left, right);   // castle stone (the start and the home straight)
            else if (spartaLook) SpartaRoad(left, right);   // SPARTA's dusty road
            else
            {
                var ground = MakeBox("Ground", left, right, top, KillY - 4f, groundLine, groundGlow);
                // GALAXY RUN: the low lane still rests on it, but there's nothing to see - only space and the boards
                if (galaxyLook && ground != null) foreach (var r in ground.GetComponentsInChildren<Renderer>()) r.enabled = false;
            }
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
    }
}
