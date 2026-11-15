using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    // =====================================================================
    // DARK MAGE CASTLE "more action" (docs/design/CASTLE_ACTION_PLAN.md). For now only in PRACTICE on the castle
    // (`castleAction`); online rooms and bot matches build the castle as before. Everything here is drawn
    // from the seed in build order like the rest of the castle, and nothing here runs (or draws a random
    // number) unless castleAction is on, so the normal castle stays exactly the same.
    // =====================================================================
    public partial class LevelGenerator
    {
        /// <summary>Practice on the castle gets the "more action" castle (tests switch it off to check the plain one).</summary>
        public static bool CastleActionInPractice = true;
        /// <summary>Tests (BotSim): the "more action" castle in bot matches too.</summary>
        public static bool CastleActionEverywhere;
        bool castleAction;
        /// <summary>The newest castle ideas, PRACTICE only for now (no bots taught yet): chandeliers throw the way they
        /// lean (back too) or drop you, the library tower before the straight, lifts that sink into the spikes, cracked
        /// bricks in bridges, axes sweeping along the floor. LevelGenerator.CastleTower.cs.</summary>
        bool castleNew;
        /// <summary>Tests (BotSim): the newest castle ideas in bot matches too (they're practice only otherwise).</summary>
        public static bool CastleNewEverywhere;
        /// <summary>This track is the "more action" castle (practice).</summary>
        public bool IsCastleAction { get { return castleAction; } }
        int castleBoulders, castleSpirits;

        /// <summary>Castle obstacles are drawn and collided this much bigger in the "more action" castle.</summary>
        float S { get { return castleAction ? 1.5f : 1f; } }

        /// <summary>The widest block of height h a full jump still clears at speed v (with the usual margin).</summary>
        float MaxJumpWidth(float h, float v)
        {
            float v0 = runner.jumpVelocity, gUp = runner.GravityUp, gDown = runner.GravityDown;
            float apex = v0 * v0 / (2f * gUp), hh = h + 0.25f;
            if (hh >= apex) return 0.6f;
            float t1 = (v0 - Mathf.Sqrt(v0 * v0 - 2f * gUp * hh)) / gUp;
            float t2 = v0 / gUp + Mathf.Sqrt(2f * (apex - hh) / gDown);
            return Mathf.Max(0.6f, (t2 - t1) * v - 0.7f);
        }

        // ---------- the new small hazards (in the flat runs) ----------

        // ---------- variety: what was just built is picked less often ----------

        readonly List<string> recentKinds = new List<string>();
        float Fresh(string kind) { return recentKinds.Contains(kind) ? 0.15f : 1f; }
        void Used(string kind) { recentKinds.Add(kind); if (recentKinds.Count > 4) recentKinds.RemoveAt(0); }

        /// <summary>
        /// The small obstacles of the castle's flat stretches: mostly moving ones (axe, spiked mace, crusher, rhythmic
        /// spikes, falling stones, bats), now and then a plain block or a book. Its width; 0 = this spot must stay clear;
        /// -1 = no room; float.MinValue = place a classic one.
        /// </summary>
        float ActionSmall(Lane L, float x, float right, float d, float reach)
        {
            float v = SpeedAt(Dist(x)), top = L.top;
            float wAxe = 1f * Fresh("axe"), wMace = 0.9f * Fresh("mace"), wCrush = 0.7f * Fresh("crusher"), wPulse = 1.3f * Fresh("pulse");
            float wStone = 0.6f * Fresh("stone"), wClassic = 0.35f * Fresh("classic");
            float roll = R(0f, wAxe + wMace + wCrush + wPulse + wStone + wClassic);
            if ((roll -= wClassic) < 0f) return float.MinValue;
            int swingKind = 0;
            if ((roll -= wAxe) < 0f) swingKind = 1; else if ((roll -= wMace) < 0f) swingKind = 2;
            if (swingKind > 0)
            {
                // a swinging axe / spiked mace at head height: don't jump while it sweeps past
                bool mace = swingKind == 2;
                // practice: sometimes it sweeps along the floor instead (jump it as it comes); that one swings wide
                bool low = castleNew && Chance(0.45f);
                float w = low ? 6f : 5f;
                if (x + w + reach * 0.5f > right) return -1f;
                if (SmallBlocked(L, x - 1f, x + w + 1f)) return 0f;
                // (a low one swings wide: high at its ends - run under it then - and just over the floor in the middle - jump it)
                // (a low one swings only a little - it stays low, so a jump always clears it; wider swings left moments
                // nothing could get past)
                MakeAxe(x + w * 0.5f, top, R(0f, 1f), R(1.6f, 2.8f), low ? R(12f, 18f) : R(40f, 65f), mace, low);
                L.busy.Add(new Vector2(x - v * 0.5f, x + w + reach * 0.5f));
                smallLand = x + w;
                Used(mace ? "mace" : "axe");
                return w;
            }
            if ((roll -= wCrush) < 0f)
            {
                // a crusher (sometimes two side by side, out of step)
                int n = Chance(0.4f) ? 2 : 1;
                float w = n * 2.2f;
                if (x + w + reach * 0.5f > right) return -1f;
                if (SmallBlocked(L, x - 1f, x + w + 1f)) return 0f;
                // (practice: it lies longer after a slam, so the cycle is longer too - still >= 1.2 s up to run under)
                float ph = R(0f, 1f), per = castleNew ? R(3.0f, 3.6f) : R(2f, 2.8f);
                for (int i = 0; i < n; i++) MakeCrusher(x + 1.1f + i * 2.2f, top, per, ph + i * 0.5f, L.slabAbove || L.ln < 2);
                L.busy.Add(new Vector2(x - v * 0.5f, x + w + reach * 0.5f));
                smallLand = x + w;
                Used("crusher");
                return w;
            }
            if ((roll -= wPulse) < 0f)
            {
                // longer than one jump: you have to touch down on it while the spikes are in (a jump easily covers
                // the 0.45 s they're out); up 0.45 s, down 1.35 s
                // (practice: a strip about a jump long that stays down longer - run across while it's down, or jump
                // its rise; the longer always-a-jump-too-short one was impossible to time)
                int count = Mathf.CeilToInt(reach * (castleNew ? R(1.0f, 1.15f) : R(1.25f, 1.45f)) / 0.6f);
                float w = count * 0.6f;
                if (x + w + reach * 0.4f > right) return -1f;
                if (SmallBlocked(L, x - v * 0.5f - 1f, x + w + reach * 0.8f)) return 0f;
                MakePulseSpikes(x, top, count, castleNew ? 2.6f : 1.8f, R(0f, 1f));
                if (castleNew) lastPulse.upFraction = 0.23f;   // up 0.6 s, down 2.0 s
                L.busy.Add(new Vector2(x - v * 0.5f, x + w + reach * 0.8f));
                smallLand = HintJumpOverNoHint(x, w, v);
                Used("pulse");
                return w;
            }
            {
                int n = 1 + rng.Next(0, 2);
                float w = (n - 1) * 4.5f + 1f;
                if (x + w + reach * 0.5f > right) return -1f;
                if (SmallBlocked(L, x - 1f, x + w + 1f)) return 0f;
                for (int i = 0; i < n; i++) MakeFallingStone(x + 0.5f + i * 4.5f, top, R(2.8f, 3.6f), R(0f, 1f), L.slabAbove || L.ln < 2);
                L.busy.Add(new Vector2(x - v * 0.4f, x + w + reach * 0.8f));
                smallLand = x + w + v * 0.45f;   // (you may have to jump a stone lying on the floor)
                Used("stone");
                return w;
            }
        }

        /// <summary>A small obstacle may not go over [a, b]: a spot kept clear (practice: nor under a box).</summary>
        bool SmallBlocked(Lane L, float a, float b) { return Lane.Hits(L.reserved, a, b) || (castleNew && Lane.Hits(L.boxZones, a, b)); }

        /// <summary>The castle's gadgets (in place of CastleFeature on the "more action" castle), the ones just built
        /// less likely to come again.</summary>
        float ActionFeature(Lane L, float x, float b)
        {
            float dist = Dist(x), d = DifficultyAt(dist);
            bool deadly = dist >= DeadlyFrom, upper = L.ln > 0, branch = lanes[1] != null;
            bool open = L.topLane, gap = upper || deadly;   // a chandelier needs the open hall above; a pit needs a floor below or spikes
            float wChasm = (gap ? 1f : 0f) * Fresh("chasm");
            float wCrumble = (gap ? 0.9f : 0f) * Fresh("crumble");
            float wLift = (gap ? 0.9f : 0f) * Fresh("lift");
            float wAcross = (open && gap ? 0.6f : 0f) * Fresh("across");
            float wChain = (open && gap ? 0.8f : 0f) * Fresh("chain");
            float wPlat = (open && gap ? 0.7f : 0f) * Fresh("platform");
            float wWall = (open ? 0.7f : 0f) * Fresh("wallswing");
            float wBalls = (dist > 90f ? 0.7f : 0f) * Fresh("balls");
            float wFire = (dist > 60f ? 0.5f : 0f) * Fresh("fire");
            float wLottery = 0.35f * Fresh("lottery");
            float wBlue = (branch && !L.blueUsed ? 0.5f : 0f) * Fresh("blue");
            float wBridge = castleNew && gap ? 0.9f * Fresh("bridge") : 0f;   // (practice only, and no random number drawn otherwise)
            float roll = R(0f, wChasm + wCrumble + wLift + wAcross + wChain + wPlat + wWall + wBalls + wFire + wLottery + wBlue + wBridge);
            string kind; float nx;
            if ((roll -= wBridge) < 0f) { kind = "bridge"; nx = CrackedBridge(L, x, b, deadly); }
            else if ((roll -= wChain) < 0f) { kind = "chain"; nx = ChandelierChain(L, x, b, deadly); }
            else if ((roll -= wPlat) < 0f) { kind = "platform"; nx = PlatformSwing(L, x, b, deadly); }
            else if ((roll -= wWall) < 0f) { kind = "wallswing"; nx = WallSwing(L, x, b); }
            else if ((roll -= wAcross) < 0f) { kind = "across"; nx = AcrossChandelier(L, x, b, deadly); }
            else if ((roll -= wLift) < 0f) { kind = "lift"; nx = LiftPit(L, x, b, deadly); }
            else if ((roll -= wCrumble) < 0f) { kind = "crumble"; nx = CrumbleFloor(L, x, b, deadly); }
            else if ((roll -= wBalls) < 0f) { kind = "balls"; nx = Barrels(L, x, b); }
            else if ((roll -= wFire) < 0f) { kind = "fire"; nx = Fireballs(L, x, b); }
            else if ((roll -= wBlue) < 0f) { kind = "blue"; nx = BlueMirror(L, x, b); }
            else if ((roll -= wLottery) < 0f) { kind = "lottery"; nx = MirrorLottery(L, x, b); }
            else { kind = "chasm"; nx = Chasm(L, x, b, deadly, d); }
            if (nx > x) Used(kind);
            return nx;
        }

        // ---------- the new gadgets ----------

        /// <summary>A wall far too tall to jump, a chandelier before it: grab it and let go (tilted forward) over the wall.</summary>
        float WallSwing(Lane L, float x, float b)
        {
            if (!L.topLane) return x;
            float v = SpeedAt(Dist(x)), top = L.top;
            float px = x + v * 0.8f + 3f;
            const float wallH = 3.2f;
            float ww = R(1f, 1.6f);
            var pivot = new Vector2(px, top + RingHeight + Chandelier.Rope);
            var swings = new List<SwingThrow[]>();
            foreach (float a0 in GrabAngles) swings.Add(Swing(pivot, a0, v, false, top).ToArray());
            // the nearest wall that every forward throw clears (and lands behind)
            float w0 = float.NaN;
            for (float tryW = px + 4.6f; tryW <= px + 4.6f + v * 0.6f; tryW += 0.5f)
            {
                bool all = true;
                foreach (var sw in swings)
                {
                    foreach (var st in sw)
                        if (st.forward && !ClearsWall(st, tryW, tryW + ww, top + wallH, top)) { all = false; break; }
                    if (!all) break;
                }
                if (all) { w0 = tryW; break; }
            }
            if (float.IsNaN(w0)) return x;
            float w1 = w0 + ww, end = w1 + v * 1.2f + 2f;
            if (end > b - 1f || !L.Free(x, end)) return x;
            CastleFloorPiece(L.ln, x, end);
            MakeStone("CastleWall", w0, w1, top + wallH, top, 8, CastleLook.Edge);
            var chW = MakeChandelier(px, top, false, w1 + 0.5f, end, top);
            chW.wallFrom = w0; chW.wallTo = w1; chW.wallTop = top + wallH;
            HintPress(px - 0.5f - v * 0.22f, FullHold);
            Feat(L, new Vector2(x, end));
            CastleSection(L, px - 2f, w1);
            return end;
        }

        /// <summary>Does this throw pass over the wall [w0, w1] (top wTop) and come down behind it?</summary>
        bool ClearsWall(SwingThrow st, float w0, float w1, float wTop, float floor)
        {
            float x = st.c.x, y = st.c.y, vy = st.kick, gUp = runner.GravityUp, gDown = runner.GravityDown;
            for (int i = 0; i < 300; i++)
            {
                vy -= (vy < 0f ? gDown : gUp) * 0.01f;
                y += vy * 0.01f;
                x += st.vx * 0.01f;
                if (x + 0.35f > w0 && x - 0.35f < w1 && y - 0.9f < wTop + 0.15f) return false;
                if (y - 0.9f <= floor) return x - 0.3f > w1 + 0.3f;
            }
            return false;
        }

        /// <summary>A pit with a stone lift bobbing up and down over it: jump onto it, ride, jump off.</summary>
        float LiftPit(Lane L, float x, float b, bool deadly)
        {
            float v = SpeedAt(Dist(x)), reach = Reach(x, 0f), top = L.top, d = DifficultyAt(Dist(x));
            float e0 = x + 2f;
            // (wider, slower and closer than NEON GAUNTLET's: it moves over a deadly pit)
            float px = e0 + R(1.5f, Mathf.Max(1.8f, reach * 0.3f));
            float w = 4f + v * 0.3f;
            float platEnd = px + w, e1 = platEnd + R(1.5f, Mathf.Max(1.8f, reach * 0.3f));
            float end = Mathf.Max(e1 + 0.5f, platEnd + v * 0.9f + 1f);   // the full jump off the lift lands on plain floor
            // practice: now and then a lift that sinks into the spikes at the bottom of its ride (no warning: jump off in time)
            bool sinks = castleNew && Chance(0.35f);
            bool spikes = sinks || PickDeadly(L, deadly);
            if (end + v * 0.5f > b - 1f || !L.Free(x, end + 2f)) return x;
            if (!spikes && !LowerFree(lanes[L.ln - 1], e0, e1, v)) { if (!deadly) return x; spikes = true; }
            CastleFloorPiece(L.ln, x, e0);
            MakePit(L, e0, e1, spikes);
            CastleFloorPiece(L.ln, e1, end);
            var go = MakeStone("CastleLift", px, platEnd, top, top - 0.5f, 1, movingColor);
            go.AddComponent<CastleSlab>();
            var body = go.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            if (sinks)
            {
                // practice: it stands level with the floor, and every few seconds slowly sinks into the spikes - whoever
                // is on it then jumps off in time. Someone just about to land on it: that time it doesn't go down.
                var sl = go.AddComponent<SinkingLift>();
                sl.restY = go.transform.position.y; sl.lowY = sl.restY + (L.ln > 0 ? -1.25f : -2.45f);
                sl.x0 = px; sl.x1 = platEnd; sl.floorY = top; sl.period = R(3.4f, 4.2f); sl.phase = R(0f, 1f);
                float takeA = e0 - 0.35f;
                HintPress(takeA, PlanHold(v, takeA, px + w * 0.4f, 0f, px - 0.3f, 0.3f, px));
                HintPress(platEnd - 0.35f, FullHold);
                Feat(L, new Vector2(x, end + 2f));
                CastleSection(L, e0, e1);
                return end;
            }
            var mp = go.AddComponent<MovingPlatform>();
            // round the floor's height; on an upper floor (its spiked trough is only 1 m deep) from 0.35 m below the
            // floor upwards, and less: its top stays low enough to jump onto from just before it
            float amp = L.ln > 0 ? Mathf.Lerp(0.35f, 0.6f, d) : Mathf.Lerp(0.5f, 1f, d);
            float lift = L.ln > 0 ? amp - 0.35f : 0f;
            mp.Init((Vector2)go.transform.position + new Vector2(0f, lift), new Vector2(0f, amp), R(2.6f, 3.4f), R(0f, 1f));
            AddMovingHints(mp, top, e0, px, platEnd, e1, v, w);
            Feat(L, new Vector2(x, end + 2f));
            CastleSection(L, e0, e1);
            return end;
        }

        /// <summary>A floor of stones over a pit that drop away one after another and come back: jump the gap that
        /// moves along. They shake before they go.</summary>
        float CrumbleFloor(Lane L, float x, float b, bool deadly)
        {
            float v = SpeedAt(Dist(x)), reach = Reach(x, 0f), top = L.top;
            float e0 = x + 2f;
            int count = Mathf.RoundToInt(R(5f, 9f));
            float e1 = e0 + count * 1.2f, end = e1 + 0.5f;
            bool spikes = PickDeadly(L, deadly);
            if (end + v * 0.5f > b - 1f || !L.Free(x, e1 + v * 0.8f + 2f)) return x;
            if (!spikes && !LowerFree(lanes[L.ln - 1], e0, e1, v)) { if (!deadly) return x; spikes = true; }
            CastleFloorPiece(L.ln, x, e0);
            MakePit(L, e0, e1, spikes);
            // stones go one after another (never more than about four at once: a gap a jump clears)
            float per = R(2.4f, 3.2f), ph = R(0f, 1f), step = R(0.25f, 0.4f);
            for (int i = 0; i < count; i++)
            {
                float s0 = e0 + i * 1.2f;
                var stone = MakeStone("CrumbleStone", s0, s0 + 1.2f, top, top - 0.5f, 1, crumbleColor);
                if (L.ln > 0) stone.AddComponent<CastleSlab>();
                var tc = stone.AddComponent<TimedCrumble>();
                tc.period = per; tc.phase = ph + i * step; tc.floorY = top; tc.x0 = s0; tc.width = 1.2f;
            }
            CastleFloorPiece(L.ln, e1, end);
            Feat(L, new Vector2(x, e1 + v * 0.8f + 2f));
            CastleSection(L, e0, e1);
            return end;
        }

        /// <summary>Spikes all round a bouncing ball (the look: its hit box stays the same).</summary>
        void SpikeBall(CastleBarrel b)
        {
            var body = b.transform.Find("Body");
            Color c = NeonDraw.Hdr(hazardColor, hazardGlow);
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4f;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a));
                NeonDraw.Line(body, "Spike", c, 0.05f, false, new[] { dir * b.radius, dir * (b.radius + 0.25f) }, 7);
            }
        }

        void MakeCrusher(float cx, float top, float period, float phase, bool underCeiling)
        {
            var go = new GameObject("Crusher");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(cx, top, 0f);
            // (practice: a slab lying on the floor is a low block an ordinary jump clears - 0.9 m, so the jump must be a real one)
            float bw = castleNew ? 1.2f : 1.6f, bh = castleNew ? 0.9f : 1.2f;
            float upBottom = (underCeiling ? CastleLaneGap - SlabThick : 6.6f) - bh;
            var block = new GameObject("Block").transform;
            block.SetParent(go.transform, false);
            NeonDraw.Fill(block, "Fill", Vector2.zero, new Vector2(bw, bh), CastleLook.Fill, 6);
            NeonDraw.Line(block, "Rim", NeonDraw.Hdr(CastleLook.Stone, 1.8f), 0.07f, true, NeonDraw.RectPoints(Vector2.zero, new Vector2(bw, bh)), 7);
            // spikes along its bottom: it's the dangerous side
            NeonDraw.Line(block, "Teeth", NeonDraw.Hdr(hazardColor, hazardGlow), 0.06f, false, SpikePoints(Mathf.RoundToInt(bw / 0.4f), 0.4f, -0.25f, false), 7);
            block.Find("Teeth").localPosition = new Vector3(-bw * 0.5f, -bh * 0.5f, 0f);
            NeonDraw.Line(go.transform, "Chain", NeonDraw.Hdr(CastleLook.Stone, 1.2f, 0.8f), 0.05f, false, new[] { new Vector3(0f, upBottom + bh), new Vector3(0f, upBottom + 4f) }, 5);
            var rb = block.gameObject.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            if (castleNew)
            {
                // practice: its top is solid stone you can land and stand on; only its sides and spiked bottom hurt
                var solid = block.gameObject.AddComponent<BoxCollider2D>();
                solid.size = new Vector2(bw, bh);
                block.gameObject.AddComponent<CastleSlab>();
                var edges = new GameObject("Edges");
                edges.transform.SetParent(block, false);
                foreach (var e in new[] { new Vector4(-bw * 0.5f - 0.05f, 0f, 0.2f, bh - 0.15f), new Vector4(bw * 0.5f + 0.05f, 0f, 0.2f, bh - 0.15f),
                                          new Vector4(0f, -bh * 0.5f - 0.1f, bw - 0.1f, 0.3f) })
                {
                    var ec = edges.AddComponent<BoxCollider2D>();
                    ec.isTrigger = true;
                    ec.offset = new Vector2(e.x, e.y);
                    ec.size = new Vector2(e.z, e.w);
                }
                edges.AddComponent<Hazard>();
            }
            else
            {
                var col = block.gameObject.AddComponent<BoxCollider2D>();
                col.isTrigger = true;
                col.size = new Vector2(bw - 0.1f, bh + 0.15f);
                col.offset = new Vector2(0f, -0.05f);
                block.gameObject.AddComponent<Hazard>();
            }
            var dust = Particles.DarkFlames(go.transform, new Vector3(0f, upBottom, 0f), 18f, new Vector3(1.4f, 0.05f, 0.01f), -2.5f, 0.12f, 5);
            dust.name = "Dust";
            var dm = dust.main; dm.startColor = new ParticleSystem.MinMaxGradient(CastleLook.Stone, CastleLook.Edge);
            var c = go.AddComponent<Crusher>();
            // practice: it slams right down onto the floor (run under while it's up, or jump it while it lies there);
            // else it stops over your head
            c.floorY = top; c.period = period; c.phase = phase; c.downBottom = castleNew ? 0f : 2.0f; c.upBottom = upBottom;
            c.width = bw; c.height = bh; c.fair = castleNew;
            if (castleNew) c.stay = 1.2f;
            Track(go, cx + 1f);
        }

        /// <summary>Where a jump over [x, x+w] lands (no bot hint: the new hazards are practice only for now).</summary>
        float HintJumpOverNoHint(float x, float w, float v) { return x + w + v * 0.45f; }

        void MakeAxe(float cx, float top, float phase, float period, float amplitude = 52f, bool mace = false, bool low = false)
        {
            var go = new GameObject(mace ? "SwingMace" : "SwingAxe");
            go.transform.SetParent(transform, false);
            // the blade's lowest point stays just above a running runner's head: an auto-runner can't wait for a gap, so
            // the axe hits only whoever jumps into its swing. A `low` one sweeps just over the floor: jump it.
            float pivotH = Mathf.Min(5.9f, CastleLaneGap - SlabThick - 0.3f), arm = mace ? pivotH - 3.2f : pivotH - 2.65f;
            if (low) arm = mace ? pivotH - 1.4f : pivotH - 0.85f;
            go.transform.position = new Vector3(cx, top + pivotH, 0f);
            NeonDraw.Line(go.transform, "Mount", NeonDraw.Hdr(CastleLook.Stone, 1.6f), 0.08f, false, new[] { new Vector3(-0.5f, 0.15f), new Vector3(0.5f, 0.15f), new Vector3(0f, 0.15f), new Vector3(0f, 0f) }, 6);
            var armT = new GameObject("Arm").transform;
            armT.SetParent(go.transform, false);
            var rb = armT.gameObject.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            NeonDraw.Line(armT, "Pole", NeonDraw.Hdr(mace ? CastleLook.Stone : CastleLook.Wood, 1.6f), mace ? 0.06f : 0.09f, false, new[] { Vector3.zero, new Vector3(0f, -arm) }, 6);
            Color c = NeonDraw.Hdr(hazardColor, hazardGlow);
            var hit = new GameObject("BladeHit");
            hit.transform.SetParent(armT, false);
            float hitReach;
            if (mace)
            {
                // a spiked iron ball on the chain: its bottom swings just over your head
                hitReach = arm + 0.65f;
                var ballC = new Vector3(0f, -hitReach);
                NeonDraw.Fill(armT, "Ball", ballC, new Vector2(0.75f, 0.75f), CastleLook.Fill, 6);
                NeonDraw.Line(armT, "BallRim", c, 0.07f, true, NeonDraw.CirclePoints(ballC, 0.5f, 16), 7);
                for (int k = 0; k < 8; k++)
                {
                    float a = k * Mathf.PI / 4f;
                    var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a));
                    NeonDraw.Line(armT, "Spike", c, 0.05f, false, new[] { ballC + dir * 0.45f, ballC + dir * 0.75f }, 7);
                }
                hit.transform.localPosition = ballC;
                var cc = hit.AddComponent<CircleCollider2D>();
                cc.isTrigger = true;
                cc.radius = 0.6f;
            }
            else
            {
                // a crescent blade either side of the pole's end
                var blade = new List<Vector3>();
                for (int i = 0; i <= 10; i++) { float a = Mathf.Lerp(-1.1f, 1.1f, i / 10f); blade.Add(new Vector3(Mathf.Sin(a) * 0.95f, -arm - 0.2f - Mathf.Cos(a) * 0.55f)); }
                blade.Add(new Vector3(0.35f, -arm + 0.15f)); blade.Add(new Vector3(-0.35f, -arm + 0.15f));
                NeonDraw.Line(armT, "Blade", c, 0.08f, true, blade.ToArray(), 7);
                hitReach = arm + 0.3f;
                hit.transform.localPosition = new Vector3(0f, -hitReach, 0f);
                var col = hit.AddComponent<BoxCollider2D>();
                col.isTrigger = true;
                col.size = new Vector2(1.6f, 0.75f);
            }
            hit.AddComponent<Hazard>();
            var axe = go.AddComponent<SwingAxe>();
            axe.phase = phase; axe.period = period; axe.amplitude = amplitude; axe.armLength = arm; axe.floorY = top;
            axe.hitReach = hitReach; axe.hitRadius = 0.75f; axe.blade = !mace;
            Track(go, cx + arm + 1f);
        }

        PulseSpikes lastPulse;

        void MakePulseSpikes(float x, float top, int count, float period, float phase)
        {
            var strip = MakeSpikes(x, top, count);
            strip.name = "PulseSpikes";
            // gather the drawing under one "Spikes" child that rises and sinks (the hit box stays: it only hurts while up)
            var holder = new GameObject("Spikes").transform;
            holder.SetParent(strip.transform, false);
            var kids = new List<Transform>();
            foreach (Transform t in strip.transform) if (t != holder) kids.Add(t);
            foreach (var t in kids) t.SetParent(holder, true);
            NeonDraw.Line(strip.transform, "Slots", NeonDraw.Hdr(CastleLook.Stone, 1.2f, 0.8f), 0.04f, false, new[] { new Vector3(0f, 0.03f), new Vector3(count * 0.6f, 0.03f) }, 5);
            var p = strip.AddComponent<PulseSpikes>();
            p.period = period; p.phase = phase; p.upFraction = 0.25f; p.width = count * 0.6f;
            lastPulse = p;
        }

        void MakeFallingStone(float cx, float top, float period, float phase, bool underCeiling)
        {
            var go = new GameObject("FallingStone");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(cx, top, 0f);
            float from = underCeiling ? CastleLaneGap - SlabThick - 0.7f : 6f;
            // the crack in the ceiling it comes from
            NeonDraw.Line(go.transform, "Crack", NeonDraw.Hdr(CastleLook.Edge, 1.2f, 0.8f), 0.04f, false,
                new[] { new Vector3(-0.5f, from + 0.6f), new Vector3(-0.15f, from + 0.45f), new Vector3(0.1f, from + 0.62f), new Vector3(0.5f, from + 0.5f) }, 4);
            var stone = new GameObject("Stone").transform;
            stone.SetParent(go.transform, false);
            NeonDraw.Fill(stone, "Fill", Vector2.zero, new Vector2(0.8f, 0.8f), CastleLook.Fill, 8);
            NeonDraw.Line(stone, "Rim", NeonDraw.Hdr(hazardColor, hazardGlow), 0.07f, true,
                new[] { new Vector3(-0.45f, -0.3f), new Vector3(-0.3f, 0.42f), new Vector3(0.35f, 0.45f), new Vector3(0.48f, -0.2f), new Vector3(0.1f, -0.45f) }, 9);
            var col = stone.gameObject.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.42f;
            var rb = stone.gameObject.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            stone.gameObject.AddComponent<Hazard>();
            var shadow = new GameObject("Shadow").transform;
            shadow.SetParent(go.transform, false);
            shadow.localPosition = new Vector3(0f, 0.04f, 0f);
            NeonDraw.Line(shadow, "Ellipse", NeonDraw.Hdr(hazardColor, 1.6f, 0.8f), 0.06f, true, Ellipse(Vector2.zero, 0.6f, 0.1f), 6);
            var dust = Particles.DarkFlames(go.transform, new Vector3(0f, from + 0.3f, 0f), 14f, new Vector3(0.5f, 0.05f, 0.01f), -2.5f, 0.12f, 5);
            dust.name = "Dust";
            var dm = dust.main; dm.startColor = new ParticleSystem.MinMaxGradient(CastleLook.Stone, CastleLook.Edge);
            var fs = go.AddComponent<FallingStone>();
            fs.floorY = top; fs.dropFrom = from; fs.period = period; fs.phase = phase;
            fs.real = castleNew;   // practice: no stone ever passes through you (its shadow warns you)
            Track(go, cx + 1f);
        }

        // ---------- gargoyle fireballs ----------

        /// <summary>A gargoyle at the far end spits fireballs along the floor towards you: low ones (jump them) or
        /// high ones at head height (stay low). Tell: its eyes and mouth glow just before it spits.</summary>
        float Fireballs(Lane L, float x, float b)
        {
            float len = R(18f, 26f), v = SpeedAt(Dist(x));
            float a0 = x + 2f, a1 = a0 + len, end = a1 + 3f;
            if (end > b - 1f || !L.Free(x, end)) return x;
            CastleFloorPiece(L.ln, x, end);
            bool high = Chance(0.5f);
            float lift = high ? 2.75f : 0.7f;
            var eyes = MakeGargoyle(a1 + 0.9f, L.top, lift);
            // one ball at a time: two close behind each other can't both be jumped (developer, 2026-11-05)
            const int balls = 1;
            float phase = R(0f, 1f);
            for (int i = 0; i < balls; i++)
            {
                var ball = MakeBarrel(a0, a1, L.top, true, phase + (float)i / balls, 0.45f, 7f, lift);
                ball.tell = eyes;
                // the ball itself is a fireball: dark flames streaming behind it
                var f = CastleLook.Flames(ball.transform.Find("Body"), new Vector3(0.3f, 0f, 0f), 30f, 0.25f, 8, true);
                var m = f.main; m.simulationSpace = ParticleSystemSimulationSpace.World;
            }
            Feat(L, new Vector2(x, end));
            CastleSection(L, a0, a1);
            return end;
        }

        LineRenderer[] MakeGargoyle(float x, float top, float mouthY)
        {
            var go = new GameObject("Gargoyle");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(x, top + mouthY, 0f);
            Color stone = NeonDraw.Hdr(CastleLook.Stone, 1.8f);
            // a stone head on a corbel in the wall: horns, brow, open jaw facing you
            NeonDraw.Fill(go.transform, "Fill", new Vector2(0.15f, 0.1f), new Vector2(0.9f, 0.9f), CastleLook.Fill, 3);
            NeonDraw.Line(go.transform, "Head", stone, 0.07f, false, new[] { new Vector3(0.6f, -0.5f), new Vector3(0.4f, 0.45f), new Vector3(0.1f, 0.6f), new Vector3(-0.35f, 0.4f),
                new Vector3(-0.45f, 0.1f), new Vector3(-0.2f, 0.05f), new Vector3(-0.45f, -0.25f), new Vector3(-0.1f, -0.45f), new Vector3(0.6f, -0.5f) }, 5);
            NeonDraw.Line(go.transform, "Horn", stone, 0.06f, false, new[] { new Vector3(0.15f, 0.55f), new Vector3(0.35f, 0.95f), new Vector3(0.45f, 0.5f) }, 5);
            Color dim = NeonDraw.Hdr(new Color(1f, 0.45f, 0.15f), 0.6f, 0.8f);
            var eye = NeonDraw.Line(go.transform, "Eye", dim, 0.09f, false, new[] { new Vector3(-0.2f, 0.25f), new Vector3(0.0f, 0.3f) }, 6);
            var mouth = NeonDraw.Line(go.transform, "Mouth", dim, 0.08f, true, new[] { new Vector3(-0.42f, 0.02f), new Vector3(-0.15f, -0.05f), new Vector3(-0.4f, -0.2f) }, 6);
            if (mouthY > 1.5f)   // a high gargoyle sits on a pillar
                NeonDraw.Line(go.transform, "Pillar", stone, 0.06f, false, new[] { new Vector3(0.6f, -0.5f), new Vector3(0.6f, -mouthY), new Vector3(0.1f, -mouthY), new Vector3(0.1f, -0.45f) }, 4);
            Track(go, x + 1f);
            return new[] { eye, mouth };
        }

        // ---------- chandelier chains ----------

        /// <summary>
        /// 2-3 chandeliers in a row over a chasm (spikes, or the floor below on an upper floor): grab the first with a
        /// jump, let go to fly into the next, and from the last onto the far side. Every next ring sits where the
        /// throws from the one before fly through its grab zone (the same swing / throw maths as the runner).
        /// </summary>
        const float ChainGrabDx = 2.2f, ChainGrabBelow = 3.2f;

        float ChandelierChain(Lane L, float x, float b, bool deadly)
        {
            if (!L.topLane) return x;
            float v = SpeedAt(Dist(x)), reach = Reach(x, 0f), top = L.top;
            int want = Chance(0.4f) ? 3 : 2;
            float px = x + v * 0.8f + 3f;
            if (b - x < v * 3f + 20f || !L.Free(x, x + v * 3f + 15f)) return x;   // no room for a chain here: don't plan one
            var rings = new List<float> { px };
            var angles = new List<float>(GrabAngles);
            var ringAngles = new List<List<float>> { angles };   // how the runner meets each ring
            float gUp = runner.GravityUp, gDown = runner.GravityDown;
            for (int k = 1; k < want; k++)
            {
                var pivot = new Vector2(rings[k - 1], top + RingHeight + Chandelier.Rope);
                float ringY = top + RingHeight, yLo = ringY - ChainGrabBelow + 0.1f, yHi = ringY - Chandelier.GrabBelowMin - 0.1f;
                // every throw is flown once: where it passes through the grab band's height (x from..to), at most twice
                var flights = new List<Vector4>();
                var pumpedOf = new List<bool>();
                foreach (float a0 in angles)
                    foreach (var st in Swing(pivot, a0, v, false, top))
                    {
                        if (!st.forward) continue;   // you can only let go while tilted forward
                        flights.Add(BandPass(st.c, st.vx, st.kick, gUp, gDown, yLo, yHi, top));
                        pumpedOf.Add(st.pumped);
                    }
                float bestX = float.NaN; int bestScore = 0; Vector2 bestAt = Vector2.zero;
                for (float nx = rings[k - 1] + 5f; nx <= rings[k - 1] + v * 2.5f; nx += 0.5f)
                {
                    float gx0 = nx - ChainGrabDx + 0.1f, gx1 = nx + ChainGrabDx - 0.1f;
                    int pumpedAll = 0, pumpedHit = 0, plainHit = 0;
                    var hits = new List<float>();
                    for (int i2 = 0; i2 < flights.Count; i2++)
                    {
                        var b4 = flights[i2];
                        float at = float.NaN;
                        if (b4.x < gx1 && b4.y > gx0) at = Mathf.Max(b4.x, gx0);
                        else if (b4.z < gx1 && b4.w > gx0) at = Mathf.Max(b4.z, gx0);
                        if (pumpedOf[i2]) pumpedAll++;
                        if (float.IsNaN(at)) continue;
                        if (pumpedOf[i2]) { pumpedHit++; hits.Add(at); } else plainHit++;
                    }
                    // after swinging back once, (nearly) every forward throw reaches it; better still if it needs that swing
                    if (pumpedAll == 0 || pumpedHit < pumpedAll * 0.85f) continue;
                    int score = pumpedHit * 2 - plainHit;
                    if (score > bestScore) { bestScore = score; bestX = nx; bestAt = new Vector2(hits[hits.Count / 2], (yLo + yHi) * 0.5f); }
                }
                if (float.IsNaN(bestX)) break;
                rings.Add(bestX);
                // how the runner meets the next ring: its angle on that rope, give or take a little
                var np = new Vector2(bestX, top + RingHeight + Chandelier.Rope);
                Vector2 dd = bestAt - np;
                float th = Mathf.Atan2(dd.x, -dd.y) * Mathf.Rad2Deg;
                angles = new List<float> { th - 6f, th, th + 6f };
                ringAngles.Add(angles);
            }
            // the longest chain that fits here (three rings, else two)
            float far = float.NaN;
            while (rings.Count >= 2)
            {
                float f = PlanAcross(rings[rings.Count - 1], top, v, ringAngles[rings.Count - 1].ToArray());
                if (!float.IsNaN(f) && f + v * 0.9f + 3f <= b && L.Free(x, f + v * 0.6f + 2f)) { far = f; break; }
                rings.RemoveAt(rings.Count - 1);
            }
            if (float.IsNaN(far)) return x;
            float e0 = px, e1 = far, end = e1 + (castleAction ? v * 0.9f + 1f : 1f);   // (the "more action" castle: a long throw lands on plain floor)
            bool spikes = PickDeadly(L, deadly);
            if (!spikes && !LowerFree(lanes[L.ln - 1], e0, e1, v)) { if (!deadly) return x; spikes = true; }   // busy below: a spiked trough
            CastleFloorPiece(L.ln, x, e0);
            MakePit(L, e0, e1, spikes);
            CastleFloorPiece(L.ln, e1, end);
            Chandelier next = null;
            for (int i = rings.Count - 1; i >= 0; i--)
            {
                var ch = MakeChandelier(rings[i], top, false, e1, e1 + 8f, top);
                ch.next = next;
                if (i > 0) { ch.grabDx = ChainGrabDx; ch.grabBelowMax = ChainGrabBelow; }   // the next rings reach out for you
                next = ch;
            }
            HintPress(px - 0.5f - v * 0.22f, FullHold);
            Feat(L, new Vector2(x, e1 + v * 1.4f + 3f));   // (a pumped throw can land well past the edge)
            CastleSection(L, x + 1f, e1);
            return end;
        }

        // ---------- a narrow platform in a spike pit with a chandelier above it ----------

        /// <summary>
        /// Spikes below: jump onto a narrow platform in the middle of the pit, from it straight up into the chandelier
        /// above, swing (back and forth once for the long throw) and let go over the rest of the spikes.
        /// </summary>
        float PlatformSwing(Lane L, float x, float b, bool deadly)
        {
            if (!L.topLane) return x;
            float v = SpeedAt(Dist(x)), reach = Reach(x, 0f), top = L.top;
            float e0 = x + 2f;
            float pw = Mathf.Max(2.4f, 0.25f * v + 1f);
            float p0 = e0 + Mathf.Max(1.6f, reach * 0.4f), p1 = p0 + pw;
            float px = p1;   // the ring over the platform's far end: a jump from the platform grabs it
            float far = PlanAcross(px, top, v);
            if (float.IsNaN(far) || far < p1 + reach + 0.8f) return x;   // no plain jump over the rest
            float e1 = far, end = e1 + v * 0.9f + 1f;   // (a long throw lands on plain floor)
            bool spikes = PickDeadly(L, deadly);
            if (end + 2f > b || !L.Free(x, e1 + v * 0.6f + 2f)) return x;
            if (!spikes && !LowerFree(lanes[L.ln - 1], e0, e1, v)) { if (!deadly) return x; spikes = true; }
            CastleFloorPiece(L.ln, x, e0);
            MakePit(L, e0, p0, spikes);
            MakePit(L, p1, e1, spikes);
            // the platform: a stone pillar (down to the pit floor) or a short slab (over a hole / trough)
            if (L.ln == 0) MakeStone("Pillar", p0, p1, top, KillY - 4f, 4, CastleLook.Edge);
            else MakeStone("Pillar", p0, p1, top, top - SlabThick, 2, CastleLook.Edge).AddComponent<CastleSlab>();
            CastleFloorPiece(L.ln, e1, end);
            MakeChandelier(px, top, false, e1, e1 + 8f, top);
            float t1 = e0 - 0.35f;
            HintPress(t1, PlanHold(v, t1, p0 + 0.8f, 0f, -1f, 0f, p0));     // onto the platform
            HintPress(px - 0.5f - v * 0.22f, FullHold);                    // straight up into the chandelier
            Feat(L, new Vector2(x, e1 + v * 1.4f + 3f));
            CastleSection(L, e0, e1);
            return end;
        }

        /// <summary>Where a throw from c passes through the heights yLo..yHi: up to two stretches of x (xa..xb, then
        /// za..wb; NaN = none), until it is back down at the floor.</summary>
        static Vector4 BandPass(Vector2 c, float v, float kick, float gUp, float gDown, float yLo, float yHi, float floor)
        {
            var r = new Vector4(float.NaN, float.NaN, float.NaN, float.NaN);
            float x = c.x, y = c.y, vy = kick;
            int n = 0; bool inside = false;
            for (int i = 0; i < 300 && n < 2; i++)
            {
                vy -= (vy < 0f ? gDown : gUp) * 0.01f;
                y += vy * 0.01f;
                x += v * 0.01f;
                bool now = y > yLo && y < yHi;
                if (now && !inside) { if (n == 0) r.x = x; else r.z = x; inside = true; }
                if (!now && inside) { if (n == 0) r.y = x; else r.w = x; inside = false; n++; }
                if (y - 0.9f < floor) break;
            }
            if (inside) { if (n == 0) r.y = x; else r.w = x; }
            return r;
        }

        // ---------- floating brick cubes: steps up to the next floor ----------

        /// <summary>
        /// A climb from the floor at `top` to the one 7 m above: a brick block on the floor (everyone jumps onto it),
        /// two floating cubes higher and higher, then the slab above. Returns where that slab starts; the cubes go in
        /// `cubes`. Gaps and widths grow with speed, so every step is a full jump that lands well on the next.
        /// </summary>
        float PlanCubes(float px, float top, float v, List<Rect> cubes)
        {
            cubes.Clear();
            float cw = Mathf.Max(2.4f, 0.33f * v + 0.8f), gap = Mathf.Max(1.3f, 0.25f * v);
            float x = px - 2f;
            float[] tops = { 1.5f, 3.25f, 5f };
            for (int k = 0; k < tops.Length; k++)
            {
                float bottom = k == 0 ? 0f : tops[k] - 0.6f;
                cubes.Add(new Rect(x, top + bottom, cw, tops[k] - bottom));
                x += cw + (k == tops.Length - 1 ? Mathf.Max(1.6f, 0.3f * v) : gap);
            }
            return x;
        }

        /// <summary>Builds the climb planned by PlanCubes: the floating cubes sometimes crumble (they show cracks).
        /// Climbing is a free choice; whoever doesn't runs off the first block and stays on this floor.</summary>
        void UpCubes(Lane L, List<Rect> cubes, float slabStart, Lane up)
        {
            float v = SpeedAt(Dist(cubes[0].xMin));
            for (int k = 0; k < cubes.Count; k++)
            {
                var r = cubes[k];
                bool crumble = k > 0 && Chance(0.35f);
                var go = MakeStone(k == 0 ? "CastleWall" : (crumble ? "CrumbleStone" : "CastleCube"), r.xMin, r.xMax, r.yMax, r.yMin, k == 0 ? 3 : 1, crumble ? crumbleColor : CastleLook.Edge);
                if (k > 0) go.AddComponent<CastleSlab>();
                if (crumble)
                {
                    // the tell: cracks across its face
                    Color crack = NeonDraw.Hdr(crumbleColor, 2f);
                    float w = r.width, h = r.height;
                    NeonDraw.Line(go.transform, "Crack", crack, 0.05f, false, new[] { new Vector3(-w * 0.3f, h * 0.5f), new Vector3(-w * 0.15f, 0f), new Vector3(-w * 0.25f, -h * 0.5f) }, 7);
                    NeonDraw.Line(go.transform, "Crack", crack, 0.05f, false, new[] { new Vector3(w * 0.2f, h * 0.5f), new Vector3(w * 0.3f, h * 0.05f), new Vector3(w * 0.1f, -h * 0.3f) }, 7);
                    go.AddComponent<CrumblePlatform>().Id = switchId++;
                }
            }
            TagLane(L.ln);
            // onto the first block: everyone
            var c1 = cubes[0];
            float t1 = c1.xMin - 0.3f - v * 0.3f;
            HintPress(t1, PlanHold(v, t1, c1.xMin + 1f, c1.height, c1.xMin - 0.3f, c1.height + 0.1f, c1.xMin));
            int g = NewChoice(2, 0);
            Choices[g].upOption = 2;
            TagOption(g, 1); HintAvoid(c1.xMin + 0.5f, c1.xMax);   // stay: run off the block, back down
            TagOption(g, 2);
            for (int k = 1; k <= cubes.Count; k++)
            {
                var from = cubes[k - 1];
                float nextX = k < cubes.Count ? cubes[k].xMin : slabStart;
                float nextTop = k < cubes.Count ? cubes[k].yMax : up.top;
                float rise = nextTop - from.yMax, take = from.xMax - 0.3f;
                HintPress(take, PlanHold(v, take, nextX + 0.6f, rise, nextX - 0.3f, rise + 0.2f, nextX));
            }
            TagOption(0, 0);
        }

        // ---------- chases ----------

        void MakeChase(CastleChase.Kind kind, float triggerX, float floorTop, float endX)
        {
            if (castleNew) return;   // practice: chases come from staying on one floor too long (FloorChase), not from places
            var go = new GameObject(kind == CastleChase.Kind.Boulder ? "BoulderChase" : "SpiritChase");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(triggerX, floorTop, 0f);
            var c = go.AddComponent<CastleChase>();
            c.kind = kind; c.triggerX = triggerX; c.floorTop = floorTop; c.endX = endX;
            Track(go, endX);
        }

        /// <summary>A spirit branch: the upper floor `U` gets, at about 60 % of its length, a hole over a stretch of the
        /// floor below kept clear for whoever drops through - or (sometimes) a blue mirror down (planned before the
        /// floors are filled).</summary>
        void PlanSpiritEscape(Lane U, Lane below)
        {
            if (U == null || below == null) return;
            float hx = U.from + (U.to - U.from) * 0.6f, v = SpeedAt(Dist(hx));
            if (Chance(0.5f)) { PlanMirrorEscape(U, below, hx); return; }
            U.forcedHole = hx;
            below.reserved.Add(Land(hx - 1f, hx + v * 1.3f + 8f));
        }

        /// <summary>A blue mirror on `L` at mx to floor `T`, with the spot it sends you to kept clear. Returns mx.</summary>
        float PlanMirrorEscape(Lane L, Lane T, float mx)
        {
            if (L == null || T == null) return 0f;
            float v = SpeedAt(Dist(mx));
            if (!T.Covers(mx - 1f, mx + v * 0.7f + 6f) || !L.Covers(mx - 4f, mx + v * 0.8f + 4f)) return 0f;
            L.forcedMirror = mx;
            L.mirrorTo = T;
            T.reserved.Add(Land(mx, mx + v * 0.7f + 6f));
            return mx;
        }

        /// <summary>The planned mirror (FillLane builds it when it gets there): run in to change floor, or jump it.</summary>
        float ForcedMirror(Lane L, float x, Lane T)
        {
            float v = SpeedAt(Dist(x));
            float mx = x + 3f, after = mx + v * 0.8f + 3f;
            CastleFloorPiece(L.ln, x, after);
            MakeMirror(mx, L.top, CastleMirror.Kind.Lane, new Vector3(mx + 1.5f, T.top + 0.92f, 0f));
            int g = NewChoice(2, 0);
            if (T.ln > L.ln) Choices[g].upOption = 1; else Choices[g].downOption = 1;
            TagOption(g, 1); HintAvoid(mx - v * 0.6f, mx + 0.4f);
            TagOption(g, 2); HintJumpOver(mx - MirrorW * 0.5f, mx + MirrorW * 0.5f, MirrorH);
            TagOption(0, 0);
            L.blueUsed = true;
            L.mirrors.Add(mx);
            Feat(L, new Vector2(x, after));
            CastleSection(L, mx - 1f, mx + 1f);
            return after;
        }

        /// <summary>The planned hole (FillLane builds it when it gets there): a plain gap to jump - or drop through.</summary>
        float ForcedHole(Lane L, float x)
        {
            float v = SpeedAt(Dist(x)), reach = Reach(x, 0f);
            float e0 = x + 2f, e1 = e0 + Mathf.Max(2f, reach * 0.5f), end = e1 + 0.5f;
            CastleFloorPiece(L.ln, x, e0);
            CastleFloorPiece(L.ln, e1, end);
            L.holes.Add(new Vector2(e0, e1));
            HoleHints(L, e0, e1, v);
            Feat(L, new Vector2(x, e1 + reach * 0.6f));
            return end;
        }

        /// <summary>A hole in an upper floor: jump it (stay up) or drop through (the way down) - a free choice, the way
        /// out of a spirit chase.</summary>
        void HoleHints(Lane L, float e0, float e1, float v)
        {
            int g = NewChoice(2, 0);
            Choices[g].downOption = 1;
            float takeoff = e0 - 0.35f;
            TagOption(g, 1); HintAvoid(e0 - v * 0.5f, e1);
            TagOption(g, 2); HintPress(takeoff, PlanHold(v, takeoff, e1 + 1f, 0f, -1f, 0f, e1));
            TagOption(0, 0);
        }

        /// <summary>The Dark Mage spirit on an upper floor: it starts a little before a hole you can drop through or a blue
        /// mirror down (the escape: don't jump it). One per track.</summary>
        void TrySpirit(Lane L)
        {
            if (!castleAction || castleSpirits >= 8 || L == null) return;
            var ways = new List<float>();
            foreach (var h in L.holes) ways.Add(h.x);
            foreach (var m in L.mirrors) ways.Add(m - 1f);
            foreach (var hx in ways)
            {
                float v = SpeedAt(Dist(hx)), trig = hx - v * 3.2f;
                if (trig < L.from + v * 0.9f + 6f) continue;
                MakeChase(CastleChase.Kind.Spirit, trig, L.top, L.to);
                castleSpirits++;
                return;
            }
        }
    }
}
