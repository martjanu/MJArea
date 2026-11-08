using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    // Track sections: one obstacle each (gaps, pad walls, the "use it or avoid it" gadgets, platforms).
    public partial class LevelGenerator
    {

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
                    // Boxes every 25 m here. A box needs ground a few metres ahead (the hop lands there),
                    // so look a little behind the end of what is built; a 30 m stretch can hold two.
                    const float lag = 7f;
                    for (int n = 0; n < 4 && TryPlaceBox(sectionStart - lag, cursorX - lag); n++) { }
                    if (XOf(FinishDistance) - cursorX <= 0.5f) MakeFinishLine(XOf(FinishDistance));
                }
                else BuildRun(AfterFinish, false);
                return;
            }
            if (castle) { BuildCastleNext(); return; }
            if (sparta) { BuildSpartaNext(); return; }   // SPARTA 2.5 km: the road and the shield road   // DARK MAGE CASTLE 2.5 km: floors and branching paths
            BuildSection();
            TryPlaceBox(sectionStart, cursorX);
            sections.Add(new Section { start = sectionStart, end = lastObstacleEnd, speed = SpeedAt(Dist(sectionStart)) });
        }

        /// <summary>One obstacle (start .. end) followed by its flat run (end .. next start).</summary>
        struct Section { public float start, end, speed; }
        readonly List<Section> sections = new List<Section>();
        float lastObstacleEnd;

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
            // the door and its button in your DOORS style (only its look: the collider and the lift are the same)
            int doorStyle = Cosmetics.Mine[CosmeticSlot.Doors];
            Color doorColor, buttonColor;
            TrackSkins.DoorColors(doorStyle, doorButtonColor, out doorColor, out buttonColor);
            var door = MakeBox("Door", dx, dx + doorW, top + 7f, top, doorColor, padGlow);
            TrackSkins.DrawDoor(door.transform, doorW, 7f, doorStyle);
            MakeButton(bx, top, bw, ButtonSwitch.Kind.OpenDoor, door.transform, door.GetComponent<Collider2D>(), buttonColor, dx);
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
    }
}
