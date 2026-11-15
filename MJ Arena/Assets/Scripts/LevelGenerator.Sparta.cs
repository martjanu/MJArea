using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    // SPARTA 2.5 km (docs/design/SPARTA_MAP_SPEC.md + docs/design/SPARTA_MAP_PLAN.md), PRACTICE only for now: the road through the pass and the
    // SHIELD ROAD on top of the phalanx blocks. Built in short stretches: a stretch of road with ground obstacles, then
    // a way up (a shield launch or a plain high jump) onto 1-4 phalanx blocks with gaps between them (the wide ones need
    // a PHALANX PUSH). Staying on the road too long brings the cavalry (SpartaCavalry), so a way up is never more than
    // ~5 s of running away. From 2000 m the straight, from 2050 m Xerxes' throne (XerxesThrone).
    public partial class LevelGenerator
    {
        bool sparta, spartaLook;
        /// <summary>This track is SPARTA 2.5 km.</summary>
        public bool IsSparta { get { return sparta; } }

        void ResetSparta()
        {
            if (!spartaLook) return;   // (no random numbers drawn on other tracks: their seeds stay the same)
            aspisPlaced = 0;
            SpartaStartArch(XOf(18f));
            if (!sparta) return;   // the sprint: no chases (like the castle)
            var cav = new GameObject("SpartaCavalry");
            cav.transform.SetParent(transform, false);
            cav.AddComponent<SpartaCavalry>().level = this;
            Track(cav, float.MaxValue);
            var th = new GameObject("XerxesThroneChase");
            th.transform.SetParent(transform, false);
            var x = th.AddComponent<XerxesThrone>();
            x.level = this; x.startX = XOf(2050f); x.finishX = XOf(FinishDistance); x.roadTop = baseGroundY;
            Track(th, float.MaxValue);
        }

        float SpartaV(float x) { return SpeedAt(Dist(x)); }
        int aspisPlaced;
        /// <summary>The overhang's rock underside over the road: a tap / medium jump fits under it, a full hold hits it.</summary>
        const float OverhangH = 4.15f;   // (a human tap lasts ~0.1 s: holds up to ~0.2 s fit under; a full hold hits it)

        void BuildSpartaNext()
        {
            float x = cursorX, dist = Dist(x), d = DifficultyAt(dist), v = SpartaV(x), reach = Reach(x, 0f);
            float stop = XOf(FlatFromDistance);
            // a stretch of road: obstacles on it (calmer early on), never longer than ~5 s (the cavalry comes at 8 s)
            float roadLen = Mathf.Min(R(2.5f, 4.5f) * v, stop - x);
            float start = x;
            SpartaRoad(x, x + roadLen);
            float rx = x + Mathf.Max(4f, v * 0.6f) + (x > XOf(40f) ? v * 0.5f : 0f);   // (coming down off a block takes a while)
            float empty = dist < 300f ? 0.1f : dist < 800f ? 0.08f : dist < 1400f ? 0.05f : 0.02f;
            int guard = 0;
            float firstObstacle = float.MaxValue;
            while (rx < x + roadLen - reach && guard++ < 8)
            {
                if (Chance(empty)) { rx += v * 0.8f; continue; }
                float used = SpartaGroundObstacle(rx, x + roadLen - 2f, dist, v, reach);
                if (used > 0f) firstObstacle = Mathf.Min(firstObstacle, rx);
                if (used <= 0f) break;
                rx += used + Mathf.Max(reach * 0.6f, v * 0.55f) + R(0f, 1.5f);
            }
            cursorX = x + roadLen;
            if (cursorX >= stop - 1f) { sections.Add(new Section { start = start, end = cursorX, speed = v }); TryPlaceBox(start, Mathf.Min(cursorX, firstObstacle - reach)); return; }
            // a box on the road before its first obstacle (the hop to it mustn't land in one, nor run into the way up
            // that comes next); placed before the shield road so its boxes don't use up the turn. The next one comes
            // sooner than on the other maps (developer: more boxes)
            if (TryPlaceBox(start, Mathf.Min(start + roadLen - v * 1.2f, firstObstacle - reach))) nextBoxAt -= 12f;
            // the way up and the shield road
            SpartaPhalanxChain(cursorX, stop, dist, d, v, reach);
            sections.Add(new Section { start = start, end = cursorX, speed = v });
        }

        /// <summary>One obstacle on the road at x; its length (0 = none fitted).</summary>
        float SpartaGroundObstacle(float x, float right, float dist, float v, float reach)
        {
            float wCaltrop = 1.2f, wVent = dist >= 500f ? 0.9f : 0f, wWicker = dist >= 500f ? 0.8f : 0f, wWall = dist >= 600f ? 0.5f : 0f;
            float wImmortal = dist >= 900f ? 0.9f : 0f, wSurge = dist >= 1000f ? 0.8f : 0f, wOver = dist >= 1100f ? 0.7f : 0f, wRoll = dist >= 1300f ? 0.9f : 0f;
            float roll = R(0f, wCaltrop + wVent + wWicker + wWall + wImmortal + wSurge + wOver + wRoll);
            if ((roll -= wImmortal) < 0f && x + ImmortalAmbush.Reach + reach < right) { MakeImmortal(x); return ImmortalAmbush.Reach + v * 0.2f; }
            if ((roll -= wSurge) < 0f)
            {
                float w = R(4f, 6f);
                if (x + w + reach < right) { MakeSurge(x, w); return w + v * 0.3f; }
            }
            if ((roll -= wOver) < 0f)
            {
                float w = R(4f, 7f);
                if (x + Mathf.Max(w, 4f) + reach < right) { MakeOverhang(x, Mathf.Max(w, 4f), v); return Mathf.Max(w, 4f) + 1f; }
            }
            if ((roll -= wRoll) < 0f)
            {
                float w = R(10f, 16f);
                if (x + w + reach < right) { MakeRollingShield(x, x + w); return w; }
            }
            if ((roll -= wVent) < 0f && x + HotVent.Width + reach < right) { MakeVent(x); return HotVent.Width; }
            if ((roll -= wWicker) < 0f && x + 0.8f + reach < right) { MakeWicker(x, false); return 0.8f + v * 0.45f; }   // (a jump over it lands far)
            if ((roll -= wWall) < 0f)
            {
                float w = PhocianSteps(x, right, v);
                if (w > 0f) return w + v * 0.6f;   // (room to come down from the top step)
            }
            int n = Mathf.Clamp(Mathf.RoundToInt(R(2f, 2f + 6f * DifficultyAt(dist))), 2, 8);
            float cw = n * 0.5f;
            if (x + cw + reach > right) { n = 2; cw = 1f; if (x + cw + reach > right) return 0f; }
            MakeCaltrops(x, n);
            HintJumpOver(x, x + cw, 0.4f);
            return cw;
        }

        /// <summary>A way up, then 1-4 phalanx blocks with gaps (spear hedges on them from 300 m).</summary>
        void SpartaPhalanxChain(float x, float stop, float dist, float d, float v, float reach)
        {
            float top = baseGroundY;
            // the way up: a shield launch (it lifts you over the block's front) or a plain high jump onto the first block
            bool launch = Chance(dist < 300f ? 0.7f : 0.45f);
            float blockStart;
            if (launch)
            {
                MakeShieldLaunch(x + 1f, top);
                blockStart = x + 1f + v * 0.5f;
            }
            else blockStart = x + 2f;
            SpartaRoad(x, blockStart);
            int blocks = dist < 300f ? 1 : Mathf.Clamp(1 + rng.Next(0, dist < 800f ? 3 : 4), 1, 4);
            float bx = blockStart, pushEdge = float.NaN, lastEnd = bx;
            int built = 0;
            for (int i = 0; i < blocks; i++)
            {
                float len = blocks == 1 ? R(7f, 12f) : R(8f, dist < 800f ? 14f : 24f);
                if (i == 0 && launch) len = Mathf.Max(len, v * 1.6f);   // (the launch comes down far along it)
                if (bx + len > stop - 6f) { len = stop - 6f - bx; if (len < 5f) break; }
                var block = MakePhalanx(bx, len, top, pushEdge, i > 0 ? lastEnd : float.NaN);
                pushEdge = float.NaN;
                // a spear hedge on it, never right where you land
                // (not where you come down onto it: from the road a jump lands ~v*0.4 in, so from v*0.6 + 1 m on; never
                // on a launch's block, the launch lands anywhere along it)
                // (and a jump over it must come down on this block, not out in the gap after it)
                float hedgeFrom = Mathf.Max(len * 0.3f, v * 0.6f + 1f), hedgeTo = len - 2f - v * 0.75f;
                float hedgeAt = -100f;
                if (dist >= 300f && !(i == 0 && launch) && hedgeFrom < hedgeTo && Chance(0.65f)) { hedgeAt = R(hedgeFrom, hedgeTo); MakeSpearHedge(block, hedgeAt); }
                SpartaBlockBox(bx, len, top, v, hedgeAt);
                SpartaRoad(bx, bx + len);   // (the road goes on under the block)
                sections.Add(new Section { start = bx - 2f, end = bx + len, speed = v });
                bx += len;
                lastEnd = bx; built++;
                if (i == blocks - 1) break;
                // the gap to the next block: a plain jump early on, wider ones (a PHALANX PUSH) further on
                bool wide = dist >= 300f && Chance(0.35f);
                // (plain gaps leave a human-sized take-off window: at most 65 % of a full jump's reach)
                float gap = dist < 300f ? R(2.5f, 3.5f) : (wide ? R(reach * 0.95f, reach * 1.08f) : R(3f, reach * 0.65f));
                if (wide) pushEdge = bx;
                SpartaRoad(bx, bx + gap);
                // an arrow volley over the gap from 800 m: fall in at the wrong moment and you're out of the shield roof
                // (only over gaps a plain jump clears: falling in is a mistake, not bad luck with the shields' phase)
                if (dist >= 800f && gap >= 3f && !wide && Chance(0.5f)) MakeVolley(bx, gap);
                bx += gap;
            }
            // "Aspis": at the end of a long chain a hoplite holds out a spare shield (at most 2 a track)
            if (built >= 3 && aspisPlaced < 2 && Chance(0.5f)) { MakeAspis(lastEnd - 1.4f); aspisPlaced++; }
            cursorX = Mathf.Max(bx, x + 2f);
        }

        /// <summary>
        /// Boxes up on the shield road too (developer: more boxes): one floating over a block's rim, clear of where you
        /// land and of its spear hedge - a hop from the rim grabs it, or run underneath. ~every 12-20 m on SPARTA.
        /// </summary>
        void SpartaBlockBox(float left, float len, float top, float v, float hedgeAt)
        {
            if (boxChance <= 0f || Dist(left + len) < nextBoxAt || len < 8f) return;
            float tApex;
            Apex(PlainBoxHold, v, out tApex);
            float lead = v * tApex;
            for (float x = Mathf.Max(left + v * 0.6f + lead + 1f, XOf(nextBoxAt)); x <= left + len - 2.5f; x += 0.75f)
            {
                float take = x - lead;
                // keep the hop (take-off to landing) off the hedge
                if (hedgeAt > -50f && take - 1f < left + hedgeAt + 2.5f && x + v * 0.45f > left + hedgeAt - 1f) continue;
                var box = MakeMysteryBox(new Vector2(x, top + PhalanxBlock.RimLow + 2.7f));
                AddHint(new BotHint { kind = HintKind.Press, x = take, x2 = take, hold = PlainBoxHold, optional = true, box = box, boxX = take, boxHold = PlainBoxHold });
                nextBoxAt = Dist(x) + R(12f, 20f);
                return;
            }
        }

        // ---------- the pieces ----------

        /// <summary>The dusty road (named "Ground": runners and the cavalry treat it as the ground).</summary>
        void SpartaRoad(float left, float right)
        {
            if (right - left < 0.05f) return;
            var go = new GameObject("Ground");
            go.transform.SetParent(transform, false);
            float top = baseGroundY, bottom = KillY - 4f, w = right - left, h = top - bottom;
            go.transform.position = new Vector3(left + w * 0.5f, bottom + h * 0.5f, 0f);
            var col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(w, h);
            NeonDraw.Fill(go.transform, "Fill", Vector2.zero, new Vector2(w, h), SpartaLook.Road, 0);
            NeonDraw.Line(go.transform, "Edge", NeonDraw.Hdr(SpartaLook.RoadEdge, 1.1f), 0.05f, false,
                new[] { new Vector3(-w * 0.5f, h * 0.5f), new Vector3(w * 0.5f, h * 0.5f) }, 5);
            // the finale straight: the phalanx lines the road
            if (Dist(left) >= FlatFromDistance - 0.5f)
            {
                var row = new GameObject("Spectators").transform;
                row.SetParent(go.transform, false);
                row.localPosition = new Vector3(0f, h * 0.5f + 0.05f, 0f);
                SpartaSpectators(row, w);
            }
            Track(go, right);
        }

        /// <summary>A phalanx block: hoplites behind round shields; the shields' top rim is the floor (it bobs on the beat).</summary>
        PhalanxBlock MakePhalanx(float left, float len, float top, float pushEdge = float.NaN, float fromRim = float.NaN)
        {
            var go = new GameObject("Phalanx");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(left, top, 0f);
            var t = go.transform;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            var col = go.AddComponent<BoxCollider2D>();
            float rim = PhalanxBlock.RimLow;
            col.size = new Vector2(len, rim + 0.6f);
            col.offset = new Vector2(len * 0.5f, (rim - 0.6f) * 0.5f);
            NeonDraw.Fill(t, "Body", new Vector2(len * 0.5f, (rim - 0.6f) * 0.5f), new Vector2(len, rim + 0.6f), SpartaLook.Body, 2);
            // the hoplites' legs under the shields, the shields, the crests peeking over the rim
            int n = Mathf.Max(2, Mathf.RoundToInt(len / 0.95f));
            float step = len / n;
            for (int i = 0; i < n; i++)
            {
                float cx = step * (i + 0.5f);
                NeonDraw.Line(t, "Legs", NeonDraw.Hdr(SpartaLook.Bronze, 0.5f), 0.05f, false,
                    new[] { new Vector3(cx - 0.12f, 0f), new Vector3(cx, rim - 0.85f), new Vector3(cx + 0.12f, 0f) }, 3);
                SpartaLook.Shield(t, new Vector2(cx, rim - 0.42f), Mathf.Min(0.38f, step * 0.47f), 1.2f, 3);
            }
            // the rim you run on (brightens on the rising half: PhalanxBlock)
            NeonDraw.Line(t, "Rim", NeonDraw.Hdr(SpartaLook.BronzeGlow, 1.4f), 0.09f, false, new[] { new Vector3(0f, rim), new Vector3(len, rim) }, 5);
            // the front: its last hoplite's shield turned outward (the gap tell), the front face edge
            // neon edges like every obstacle in the game: what you can bump into glows
            NeonDraw.Line(t, "Front", NeonDraw.Hdr(SpartaLook.BronzeGlow, 3f), 0.09f, false, new[] { new Vector3(0f, 0f), new Vector3(0f, rim) }, 6);
            NeonDraw.Line(t, "Back", NeonDraw.Hdr(SpartaLook.BronzeGlow, 3f), 0.09f, false, new[] { new Vector3(len, 0f), new Vector3(len, rim) }, 6);
            NeonDraw.Line(t, "Base", NeonDraw.Hdr(SpartaLook.BronzeGlow, 1.6f), 0.05f, false, new[] { new Vector3(0f, 0.02f), new Vector3(len, 0.02f) }, 5);
            var pb = go.AddComponent<PhalanxBlock>();
            pb.length = len; pb.baseY = top;
            go.AddComponent<SoftWall>().liftOnto = true;
            Track(go, left + len);
            // bots: onto it from the road (a launch does it by itself; from the block before, the same press clears the gap)
            float v = SpartaV(left), take = left - 0.3f - v * 0.3f, hi = PhalanxBlock.RimHigh;
            if (!float.IsNaN(pushEdge))
            {
                // a wide gap from the block before: a PHALANX PUSH carries ~18 % further, so it may take off up to `room` m
                // before the edge - the bot waits for the rising half in that window (BotBrain), else jumps at the edge
                float room = Mathf.Clamp(Reach(left, 0f) * 1.18f - (left - pushEdge) - 0.5f, 0.3f, 3f);
                AddHint(new BotHint { kind = HintKind.Press, x = pushEdge - room, x2 = pushEdge - room, hold = FullHold, pushUntilX = pushEdge - 0.35f });
            }
            else if (!float.IsNaN(fromRim))
            {
                // from the block before, rim to rim: take off before its edge (never out in the gap)
                take = Mathf.Min(take, fromRim - 0.4f);
                HintPress(take, PlanHold(v, take, left + 1.2f, 0.4f, left - 0.3f, 0.55f, left));
            }
            else HintPress(take, PlanHold(v, take, left + 1.2f, hi, left - 0.3f, hi + 0.15f, left));
            return pb;
        }

        /// <summary>The front rank's spears on a block, `at` metres along it (2 m deep): down 2 beats, up 2 beats.</summary>
        void MakeSpearHedge(PhalanxBlock block, float at)
        {
            var go = new GameObject("SpearHedge");
            go.transform.SetParent(block.transform, false);
            go.transform.localPosition = new Vector3(at, PhalanxBlock.RimLow, 0f);
            var t = go.transform;
            const float depth = 2f;
            Color shaft = NeonDraw.Hdr(SpartaLook.Stone, 1.2f), tip = NeonDraw.Hdr(SpartaLook.Hazard, 2.6f);
            var down = new GameObject("Lowered").transform; down.SetParent(t, false);
            for (int i = 0; i < 3; i++)
            {
                float y = 0.45f + i * 0.15f;
                NeonDraw.Line(down, "Spear", shaft, 0.05f, false, new[] { new Vector3(0f, y), new Vector3(depth, y) }, 7);
                NeonDraw.Line(down, "Tip", tip, 0.08f, false, new[] { new Vector3(-0.35f, y), new Vector3(0.05f, y) }, 8);
            }
            var up = new GameObject("Raised").transform; up.SetParent(t, false);
            for (int i = 0; i < 4; i++)
            {
                float sx = 0.2f + i * 0.5f;
                NeonDraw.Line(up, "Spear", shaft, 0.05f, false, new[] { new Vector3(sx, 2.0f), new Vector3(sx + 0.3f, 3.1f) }, 7);
                NeonDraw.Line(up, "Tip", NeonDraw.Hdr(SpartaLook.HazardEdge, 1.4f), 0.07f, false, new[] { new Vector3(sx + 0.3f, 3.1f), new Vector3(sx + 0.36f, 3.35f) }, 8);
            }
            var glint = new GameObject("Glint").transform; glint.SetParent(t, false);
            NeonDraw.Line(glint, "Glint", NeonDraw.Hdr(SpartaLook.Tell, 3f), 0.06f, false, new[] { new Vector3(-0.5f, 0.6f), new Vector3(-0.2f, 0.6f) }, 9);
            NeonDraw.Line(glint, "Glint", NeonDraw.Hdr(SpartaLook.Tell, 3f), 0.06f, false, new[] { new Vector3(-0.35f, 0.45f), new Vector3(-0.35f, 0.75f) }, 9);
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(depth + 0.3f, 0.55f);
            col.offset = new Vector2(depth * 0.5f - 0.15f, 0.6f);
            go.AddComponent<Hazard>();
            var h = go.AddComponent<SpearHedge>();
            h.phase = R(0f, 1f);
            // bots time the spears themselves (ITimedHazard, BotBrain.DodgeTimed)
        }

        void MakeShieldLaunch(float x, float top)
        {
            var go = new GameObject("ShieldLaunch");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(x, top, 0f);
            var t = go.transform;
            // a kneeling hoplite with his shield tilted up for you to step on
            NeonDraw.Line(t, "Hoplite", NeonDraw.Hdr(SpartaLook.Bronze, 0.6f), 0.07f, false, new[] { new Vector3(-0.5f, 0f), new Vector3(-0.35f, 0.45f), new Vector3(-0.1f, 0.1f) }, 6);
            NeonDraw.Line(t, "Helm", NeonDraw.Hdr(SpartaLook.Bronze, 0.9f), 0.06f, true, SpartaLook.Circle(new Vector2(-0.45f, 0.75f), 0.14f, 8), 6);
            var arrows = new GameObject("Arrows").transform; arrows.SetParent(t, false);
            NeonDraw.Line(arrows, "Shield", NeonDraw.Hdr(SpartaLook.Tell, 2.2f), 0.1f, false, new[] { new Vector3(-0.6f, 0.2f), new Vector3(0.6f, 0.45f) }, 7);
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(1.1f, 0.4f);
            col.offset = new Vector2(0f, 0.2f);
            var pad = go.AddComponent<JumpPad>();
            pad.launchVelocity = Mathf.Sqrt(2f * runner.GravityUp * 6f);   // up 6 m
            Track(go, x + 1f);
        }

        void MakeCaltrops(float x, int n)
        {
            var go = new GameObject("Caltrops");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(x, baseGroundY, 0f);
            const float sw = 0.5f, sh = 0.4f;
            var pts = new List<Vector3>();
            for (int i = 0; i < n; i++) { pts.Add(new Vector3(i * sw, 0f)); pts.Add(new Vector3(i * sw + sw * 0.5f, sh)); }
            pts.Add(new Vector3(n * sw, 0f));
            NeonDraw.Line(go.transform, "Spikes", NeonDraw.Hdr(SpartaLook.Hazard, 2.4f), 0.07f, false, pts.ToArray(), 6);
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(Mathf.Max(0.2f, n * sw - 0.2f), sh * 0.6f);
            col.offset = new Vector2(n * sw * 0.5f, sh * 0.3f);
            go.AddComponent<Hazard>();
            Track(go, x + n * sw);
        }

        void MakeVent(float x)
        {
            var go = new GameObject("HotVent");
            go.transform.SetParent(transform, false);
            float cx = x + HotVent.Width * 0.5f;
            go.transform.position = new Vector3(cx, baseGroundY, 0f);
            var t = go.transform;
            NeonDraw.Line(t, "Mouth", NeonDraw.Hdr(SpartaLook.Tell, 1f), 0.07f, true, new[]
            {
                new Vector3(-0.6f, 0.02f), new Vector3(-0.3f, 0.12f), new Vector3(0.3f, 0.12f), new Vector3(0.6f, 0.02f), new Vector3(0f, -0.05f),
            }, 6);
            var steam = NeonDraw.Line(t, "Steam", Color.white, HotVent.Width, false, new[] { new Vector3(0f, 0f), new Vector3(0f, HotVent.Height) }, 9);
            steam.enabled = false;
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(HotVent.Width - 0.2f, HotVent.Height);
            col.offset = new Vector2(0f, HotVent.Height * 0.5f);
            go.AddComponent<Hazard>();
            go.AddComponent<HotVent>().phase = R(0f, 1f);
            Track(go, x + HotVent.Width);
        }

        /// <summary>A Persian wicker wall (gerron): you bump it (1 s stun), not a crash. Low: a jump clears it.</summary>
        void MakeWicker(float x, bool tall)
        {
            float w = 0.8f, h = tall ? 2.4f : 1.6f;
            var go = new GameObject("Wicker");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(x + w * 0.5f, baseGroundY + h * 0.5f, 0f);
            var t = go.transform;
            var col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(w, h);
            NeonDraw.Fill(t, "Fill", Vector2.zero, new Vector2(w, h), new Color(0.22f, 0.15f, 0.08f, 0.95f), 3);
            Color weave = NeonDraw.Hdr(new Color(0.6f, 0.42f, 0.22f), 0.9f);
            for (float y = -h * 0.5f + 0.2f; y < h * 0.5f; y += 0.25f)
                NeonDraw.Line(t, "Weave", weave, 0.03f, false, new[] { new Vector3(-w * 0.5f, y), new Vector3(w * 0.5f, y + 0.08f) }, 4);
            NeonDraw.Line(t, "Edge", NeonDraw.Hdr(SpartaLook.Ember, 2.8f), 0.08f, true, NeonDraw.RectPoints(Vector2.zero, new Vector2(w, h)), 6);   // neon outline
            go.AddComponent<SoftWall>();
            HintJumpOver(x, x + w, h);
            Track(go, x + w);
        }

        /// <summary>The ruined Phocian wall: 2-3 stone steps up (0.8-1.6 m) that crumble 0.6 s after you touch them. Its length.</summary>
        float PhocianSteps(float x, float right, float v)
        {
            int n = rng.Next(2, 4);
            float sx = x, total = 0f;
            var steps = new List<Vector3>();
            for (int i = 0; i < n; i++)
            {
                // (every step stays reachable from the road, ~2.1 m at most: one crumbling under you mustn't strand you)
                // (gaps of 2.5 m+ between them: a bump knocks you back into one, with room to jump again)
                float w = R(2f, 3.5f), h = Mathf.Min(1.6f, 0.8f + i * R(0.35f, 0.4f));
                steps.Add(new Vector3(sx, w, h));
                sx += w + R(2.5f, 3.2f);
            }
            total = sx - x;
            if (x + total + Reach(x, 0f) > right) return 0f;
            foreach (var s in steps)
            {
                var go = new GameObject("PhocianWall");
                go.transform.SetParent(transform, false);
                go.transform.position = new Vector3(s.x + s.y * 0.5f, baseGroundY + s.z * 0.5f, 0f);
                var col = go.AddComponent<BoxCollider2D>();
                col.size = new Vector2(s.y, s.z);
                NeonDraw.Fill(go.transform, "Stone", Vector2.zero, new Vector2(s.y, s.z), new Color(0.2f, 0.15f, 0.12f, 1f), 3);
                NeonDraw.Line(go.transform, "Top", NeonDraw.Hdr(SpartaLook.BronzeGlow, 2.8f), 0.08f, true, NeonDraw.RectPoints(Vector2.zero, new Vector2(s.y, s.z)), 6);   // neon outline
                NeonDraw.Line(go.transform, "Crack", NeonDraw.Hdr(SpartaLook.Ember, 1.2f, 0.7f), 0.03f, false, new[] { new Vector3(-0.2f, s.z * 0.5f), new Vector3(0.05f, 0f), new Vector3(-0.1f, -s.z * 0.3f) }, 5);
                go.AddComponent<SoftWall>();
                go.AddComponent<CrumblePlatform>().Id = switchId++;
                HintPress(s.x - 0.3f - v * 0.3f, PlanHold(v, s.x - 0.3f - v * 0.3f, s.x + 1f, s.z, s.x - 0.3f, s.z + 0.1f, s.x));
                Track(go, s.x + s.y);
            }
            return total;
        }

        // ---------- phase 2 pieces ----------

        /// <summary>The phalanx lining the finale straight (spectators, no colliders): a row of shields with crimson crests.</summary>
        void SpartaSpectators(Transform parent, float w)
        {
            for (float sx = -w * 0.5f + 0.8f; sx < w * 0.5f; sx += 1.6f)
            {
                SpartaLook.Shield(parent, new Vector2(sx, 0.75f), 0.42f, 0.7f, -21);
                NeonDraw.Line(parent, "Crest", NeonDraw.Hdr(SpartaLook.Crimson, 0.9f), 0.07f, false,
                    new[] { new Vector3(sx - 0.2f, 1.35f), new Vector3(sx, 1.5f), new Vector3(sx + 0.22f, 1.36f) }, -21);
            }
        }

        /// <summary>An arrow volley over [x, x+w] on the road (only the ground gets hit).</summary>
        void MakeVolley(float x, float w)
        {
            var go = new GameObject("ArrowVolley");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(x, baseGroundY, 0f);
            var t = go.transform;
            var sh = new GameObject("Shadow").transform; sh.SetParent(t, false); sh.localPosition = new Vector3(w * 0.5f, 0f, 0f);
            NeonDraw.Fill(sh, "Fill", new Vector2(0f, 0.05f), new Vector2(w, 0.14f), SpartaLook.Hazard, 6);
            var ar = new GameObject("Arrows").transform; ar.SetParent(t, false);
            for (int i = 0; i < 10; i++)
                NeonDraw.Line(ar, "Arrow", NeonDraw.Hdr(SpartaLook.HazardEdge, 1.6f), 0.05f, false, new[] { new Vector3(0f, 1f), new Vector3(0f, 0f) }, 9);
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(w, ArrowVolley.Low);
            col.offset = new Vector2(w * 0.5f, ArrowVolley.Low * 0.5f);
            go.AddComponent<Hazard>();
            var av = go.AddComponent<ArrowVolley>();
            av.width = w; av.phase = R(0f, 1f);
            Track(go, x + w);
        }

        /// <summary>An Immortal's ditch at x: he rises, swings across [x-0.3, x+1.5] at 0.4-1.4 m, sinks.</summary>
        void MakeImmortal(float x)
        {
            var go = new GameObject("Immortal");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(x, baseGroundY, 0f);
            var t = go.transform;
            NeonDraw.Line(t, "Ditch", NeonDraw.Hdr(SpartaLook.Tell, 0.7f, 0.8f), 0.05f, false, new[] { new Vector3(-0.4f, 0.01f), new Vector3(0.6f, 0.01f) }, 6);
            var body = new GameObject("Body").transform; body.SetParent(t, false);
            Color robe = new Color(0.16f, 0.1f, 0.2f, 1f), gold = NeonDraw.Hdr(SpartaLook.Gold, 1.6f);
            NeonDraw.Fill(body, "Robe", new Vector2(0f, 0.75f), new Vector2(0.55f, 1.5f), robe, 4);
            NeonDraw.Line(body, "Edge", NeonDraw.Hdr(new Color(0.55f, 0.35f, 0.9f), 0.9f), 0.04f, true, NeonDraw.RectPoints(new Vector2(0f, 0.75f), new Vector2(0.55f, 1.5f)), 5);
            NeonDraw.Line(body, "Mask", gold, 0.07f, true, SpartaLook.Circle(new Vector2(0f, 1.75f), 0.2f, 10), 5);
            NeonDraw.Line(body, "Eyes", NeonDraw.Hdr(SpartaLook.Dark, 1f), 0.04f, false, new[] { new Vector3(-0.1f, 1.78f), new Vector3(0.1f, 1.78f) }, 6);
            var sword = new GameObject("Sword").transform; sword.SetParent(body, false); sword.localPosition = new Vector3(0.25f, 0.9f, 0f);
            NeonDraw.Line(sword, "Blade", NeonDraw.Hdr(SpartaLook.HazardEdge, 2.2f), 0.07f, false, new[] { new Vector3(0f, 0f), new Vector3(1.3f, 0f) }, 7);
            var glint = new GameObject("Glint").transform; glint.SetParent(body, false);
            NeonDraw.Line(glint, "Glint", NeonDraw.Hdr(SpartaLook.Tell, 3f), 0.05f, false, new[] { new Vector3(-0.25f, 1.95f), new Vector3(0.05f, 1.65f) }, 8);
            NeonDraw.Line(glint, "Glint", NeonDraw.Hdr(SpartaLook.Tell, 3f), 0.05f, false, new[] { new Vector3(-0.25f, 1.65f), new Vector3(0.05f, 1.95f) }, 8);
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(ImmortalAmbush.Reach + 0.3f, 1.0f);
            col.offset = new Vector2((ImmortalAmbush.Reach - 0.3f) * 0.5f, 0.9f);
            go.AddComponent<Hazard>();
            go.AddComponent<ImmortalAmbush>().phase = R(0f, 1f);
            Track(go, x + ImmortalAmbush.Reach);
        }

        /// <summary>A sea surge over [x, x+w] of road: a stun and a wash back, not a crash.</summary>
        void MakeSurge(float x, float w)
        {
            var go = new GameObject("SeaSurge");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(x, baseGroundY, 0f);
            var t = go.transform;
            var water = new GameObject("Water").transform; water.SetParent(t, false);
            NeonDraw.Fill(water, "Fill", new Vector2(w * 0.5f, 0.5f), new Vector2(w, 1f), new Color(0.2f, 0.35f, 0.5f, 0.75f), 8);
            NeonDraw.Line(t, "Foam", NeonDraw.Hdr(new Color(0.85f, 0.95f, 1f), 1.5f), 0.08f, false,
                new[] { new Vector3(0f, 0f), new Vector3(w * 0.33f, 0.06f), new Vector3(w * 0.66f, -0.04f), new Vector3(w, 0.03f) }, 9);
            // the sea-side stretch: a little shore line under the road edge
            NeonDraw.Line(t, "Shore", NeonDraw.Hdr(SpartaLook.SeaHigh, 0.8f), 0.05f, false, new[] { new Vector3(-0.5f, -0.05f), new Vector3(w + 0.5f, -0.05f) }, 5);
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(w, SeaSurge.MaxH + 0.3f);
            col.offset = new Vector2(w * 0.5f, (SeaSurge.MaxH + 0.3f) * 0.5f);
            var s = go.AddComponent<SeaSurge>();
            s.width = w; s.phase = R(0f, 1f);
            Track(go, x + w);
        }

        /// <summary>A rock ceiling over [x-1.2, x+w] with caltrops under its start: only a short jump fits.</summary>
        void MakeOverhang(float x, float w, float v)
        {
            var go = new GameObject("Overhang");
            go.transform.SetParent(transform, false);
            float left = x - 1.2f, right = x + w, bottom = baseGroundY + OverhangH, top = bottom + 6f;
            go.transform.position = new Vector3((left + right) * 0.5f, (bottom + top) * 0.5f, 0f);
            var col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(right - left, top - bottom);
            NeonDraw.Fill(go.transform, "Rock", Vector2.zero, col.size, new Color(0.15f, 0.11f, 0.1f, 1f), 3);
            // neon outline of the rock's underside and sides (the part you can hit)
            float hx = col.size.x * 0.5f, hy = col.size.y * 0.5f;
            NeonDraw.Line(go.transform, "Under", NeonDraw.Hdr(SpartaLook.Ember, 2.8f), 0.09f, false,
                new[] { new Vector3(-hx, -hy + 2.5f), new Vector3(-hx, -hy), new Vector3(hx, -hy), new Vector3(hx, -hy + 2.5f) }, 6);
            go.AddComponent<Overhang>();
            go.AddComponent<SoftWall>();
            MakeCaltrops(x, 6);   // 3 m: under where a full-hold jump hits the rock and drops
            HintPress(x - v * 0.13f, 0f, true);   // a short hop only
            Track(go, right);
        }

        /// <summary>A rolling Persian shield going again and again from `right` down to `left` along the road.</summary>
        void MakeRollingShield(float left, float right)
        {
            var go = new GameObject("RollingShield");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(right, baseGroundY + RollingShield.Radius, 0f);
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = RollingShield.Radius * 0.85f;
            go.AddComponent<Hazard>();
            var look = new GameObject("Look").transform; look.SetParent(go.transform, false);
            float r = RollingShield.Radius;
            NeonDraw.Line(look, "Rim", NeonDraw.Hdr(new Color(0.7f, 0.5f, 0.25f), 1.3f), 0.08f, true, SpartaLook.Circle(Vector2.zero, r, 14), 7);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI / 4f;
                NeonDraw.Line(look, "Spoke", NeonDraw.Hdr(new Color(0.55f, 0.4f, 0.2f), 1f), 0.04f, false,
                    new[] { new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r), new Vector3(-Mathf.Cos(a) * r, -Mathf.Sin(a) * r) }, 7);
            }
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                NeonDraw.Line(look, "Spike", NeonDraw.Hdr(SpartaLook.Hazard, 2.2f), 0.06f, false,
                    new[] { new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r), new Vector3(Mathf.Cos(a) * (r + 0.22f), Mathf.Sin(a) * (r + 0.22f)) }, 8);
            }
            var rs = go.AddComponent<RollingShield>();
            rs.fromX = left; rs.toX = right; rs.roadY = baseGroundY; rs.phase = R(0f, 1f);
            Track(go, right + 1f);
        }

        /// <summary>"Aspis": a spare shield held out over the rim near a block's end (+1 shield layer).</summary>
        void MakeAspis(float x)
        {
            PhalanxBlock block = null;
            foreach (Transform c in transform)
            {
                var pb = c.GetComponent<PhalanxBlock>();
                if (pb != null && c.position.x <= x && c.position.x + pb.length >= x) { block = pb; break; }
            }
            if (block == null) return;
            var go = new GameObject("Aspis");
            go.transform.SetParent(block.transform, false);
            go.transform.position = new Vector3(x, block.transform.position.y + PhalanxBlock.RimLow + 1.1f, 0f);
            var look = new GameObject("Look").transform; look.SetParent(go.transform, false);
            SpartaLook.Shield(look, Vector2.zero, 0.45f, 2.6f, 9);
            NeonDraw.Line(look, "Glow", NeonDraw.Hdr(SpartaLook.Gold, 2.4f), 0.05f, true, SpartaLook.Circle(Vector2.zero, 0.58f, 16), 9);
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(1.1f, 1.4f);
            go.AddComponent<AspisPickup>();
        }

        // ---------- the start arch and the finish ----------

        /// <summary>Two kneeling hoplites, shields crossed over the lane, a bronze arch reading ΘΕΡΜΟΠΥΛΑΙ.</summary>
        void SpartaStartArch(float x)
        {
            var go = new GameObject("SpartaArch");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(x, baseGroundY, 0f);
            var t = go.transform;
            Color bronze = NeonDraw.Hdr(SpartaLook.Bronze, 1.6f);
            NeonDraw.Line(t, "Arch", bronze, 0.12f, false, new[] { new Vector3(-3f, 0f), new Vector3(-3f, 6f), new Vector3(3f, 6f), new Vector3(3f, 0f) }, -10);
            SpartaLook.Greek(t, "ΘΕΡΜΟΠΥΛΑΙ", new Vector2(0f, 6.6f), 0.5f, NeonDraw.Hdr(SpartaLook.BronzeGlow, 2f), -9);
            SpartaLook.Hoplite(t, new Vector2(-3.8f, 0f), 1.4f, -9);
            SpartaLook.Hoplite(t, new Vector2(3.8f, 0f), 1.4f, -9);
            SpartaLook.Shield(t, new Vector2(-3.2f, 0.9f), 0.5f, 1.4f, -9);
            SpartaLook.Shield(t, new Vector2(3.2f, 0.9f), 0.5f, 1.4f, -9);
            Track(go, x + 6f);
        }

        /// <summary>The finish: a bronze Leonidas with shield and spear raised, a row of planted spears, ΜΟΛΩΝ ΛΑΒΕ above.</summary>
        void SpartaGate(Transform t, float gateH)
        {
            Color bronze = NeonDraw.Hdr(SpartaLook.Bronze, 1.4f), crest = NeonDraw.Hdr(SpartaLook.Crimson, 2.2f);
            // Leonidas, three times your size, beside the line
            float lx = 4.5f, s = 3.2f;
            NeonDraw.Line(t, "LeoLegs", bronze, 0.16f, false, new[] { new Vector3(lx - 0.4f * s, 0f), new Vector3(lx, 0.9f * s), new Vector3(lx + 0.4f * s, 0f) }, 7);
            NeonDraw.Line(t, "LeoBody", bronze, 0.2f, false, new[] { new Vector3(lx, 0.9f * s), new Vector3(lx, 1.6f * s) }, 7);
            NeonDraw.Line(t, "LeoHead", bronze, 0.12f, true, SpartaLook.Circle(new Vector2(lx, 1.8f * s), 0.18f * s, 12), 7);
            NeonDraw.Line(t, "LeoCrest", crest, 0.16f, false, new[] { new Vector3(lx - 0.3f * s, 1.95f * s), new Vector3(lx, 2.15f * s), new Vector3(lx + 0.35f * s, 1.98f * s) }, 8);
            NeonDraw.Line(t, "LeoSpear", bronze, 0.1f, false, new[] { new Vector3(lx + 0.3f * s, 1.5f * s), new Vector3(lx + 0.8f * s, 2.7f * s) }, 7);
            SpartaLook.Shield(t, new Vector2(lx - 0.45f * s, 1.35f * s), 0.42f * s, 1.6f, 7);
            // the line: a row of planted spears
            for (int i = -4; i <= 4; i++)
                NeonDraw.Line(t, "Planted", NeonDraw.Hdr(SpartaLook.Stone, 1.3f), 0.05f, false, new[] { new Vector3(i * 0.15f + 0.6f, 0f), new Vector3(i * 0.15f + 0.6f, 2.2f) }, 6);
            SpartaLook.Greek(t, "ΜΟΛΩΝ ΛΑΒΕ", new Vector2(0f, gateH + 2.6f), 0.7f, NeonDraw.Hdr(SpartaLook.BronzeGlow, 2.4f), 9);
            t.gameObject.AddComponent<SpartaFinishRoar>();
        }
    }
}
