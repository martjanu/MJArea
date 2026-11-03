using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    // =====================================================================
    // DARK MAGE CASTLE "more action" (CASTLE_ACTION_PLAN.md). For now only in PRACTICE on the castle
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

        /// <summary>Sometimes one of the new hazards at x (axe, rhythmic spikes, falling stones): its width, 0 = keep
        /// this spot clear, -1 = no room; float.MinValue = none this time (place a classic one).</summary>
        float ActionSmall(Lane L, float x, float right, float d, float reach)
        {
            if (!Chance(0.45f)) return float.MinValue;
            float v = SpeedAt(Dist(x)), top = L.top;
            float roll = R(0f, 3f);
            if (roll < 1f)
            {
                // a swinging axe at head height: don't jump while it sweeps past
                const float w = 7f;
                if (x + w + reach * 0.5f > right) return -1f;
                if (Lane.Hits(L.reserved, x - 1f, x + w + 1f)) return 0f;
                MakeAxe(x + w * 0.5f, top, R(0f, 1f), R(1.9f, 2.5f));
                L.busy.Add(new Vector2(x - v * 0.5f, x + w + reach * 0.5f));
                smallLand = x + w;
                return w;
            }
            if (roll < 2f)
            {
                // longer than one jump: you have to touch down on it while the spikes are in (a jump covers the
                // 0.6 s they're out); up 0.6 s, down 1.0 s
                int count = Mathf.CeilToInt(reach * R(1.25f, 1.45f) / 0.6f);
                float w = count * 0.6f;
                if (x + w + reach * 0.8f > right) return -1f;
                if (Lane.Hits(L.reserved, x - v * 0.5f - 1f, x + w + reach * 0.8f)) return 0f;
                MakePulseSpikes(x, top, count, 1.6f, R(0f, 1f));
                L.busy.Add(new Vector2(x - v * 0.5f, x + w + reach * 0.8f));
                smallLand = HintJumpOverNoHint(x, w, v);
                return w;
            }
            {
                int n = 1 + rng.Next(0, 2);
                float w = (n - 1) * 4.5f + 1f;
                if (x + w + reach * 0.5f > right) return -1f;
                if (Lane.Hits(L.reserved, x - 1f, x + w + 1f)) return 0f;
                for (int i = 0; i < n; i++) MakeFallingStone(x + 0.5f + i * 4.5f, top, R(2.8f, 3.6f), R(0f, 1f), L.slabAbove || L.ln < 2);
                L.busy.Add(new Vector2(x - v * 0.4f, x + w + reach * 0.8f));
                smallLand = x + w + v * 0.45f;   // (you may have to jump a stone lying on the floor)
                return w;
            }
        }

        /// <summary>Where a jump over [x, x+w] lands (no bot hint: the new hazards are practice only for now).</summary>
        float HintJumpOverNoHint(float x, float w, float v) { return x + w + v * 0.45f; }

        void MakeAxe(float cx, float top, float phase, float period)
        {
            var go = new GameObject("SwingAxe");
            go.transform.SetParent(transform, false);
            // the blade's lowest point stays just above a running runner's head: an auto-runner can't wait for a gap, so
            // the axe hits only whoever jumps into its swing
            float pivotH = Mathf.Min(5.9f, CastleLaneGap - SlabThick - 0.3f), arm = pivotH - 2.65f;
            go.transform.position = new Vector3(cx, top + pivotH, 0f);
            NeonDraw.Line(go.transform, "Mount", NeonDraw.Hdr(CastleLook.Stone, 1.6f), 0.08f, false, new[] { new Vector3(-0.5f, 0.15f), new Vector3(0.5f, 0.15f), new Vector3(0f, 0.15f), new Vector3(0f, 0f) }, 6);
            var armT = new GameObject("Arm").transform;
            armT.SetParent(go.transform, false);
            var rb = armT.gameObject.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            NeonDraw.Line(armT, "Pole", NeonDraw.Hdr(CastleLook.Wood, 1.6f), 0.09f, false, new[] { Vector3.zero, new Vector3(0f, -arm) }, 6);
            // a crescent blade either side of the pole's end
            Color c = NeonDraw.Hdr(hazardColor, hazardGlow);
            var blade = new List<Vector3>();
            for (int i = 0; i <= 10; i++) { float a = Mathf.Lerp(-1.1f, 1.1f, i / 10f); blade.Add(new Vector3(Mathf.Sin(a) * 0.95f, -arm - 0.2f - Mathf.Cos(a) * 0.55f)); }
            blade.Add(new Vector3(0.35f, -arm + 0.15f)); blade.Add(new Vector3(-0.35f, -arm + 0.15f));
            NeonDraw.Line(armT, "Blade", c, 0.08f, true, blade.ToArray(), 7);
            var hit = new GameObject("BladeHit");
            hit.transform.SetParent(armT, false);
            hit.transform.localPosition = new Vector3(0f, -arm - 0.3f, 0f);
            var col = hit.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(1.6f, 0.75f);
            hit.AddComponent<Hazard>();
            var axe = go.AddComponent<SwingAxe>();
            axe.phase = phase; axe.period = period; axe.amplitude = 52f; axe.armLength = arm; axe.floorY = top;
            Track(go, cx + arm + 1f);
        }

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
            p.period = period; p.phase = phase; p.upFraction = 0.375f; p.width = count * 0.6f;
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
            int balls = Mathf.Clamp(Mathf.FloorToInt(len / ((v + 7f) * 1.1f)), 1, 2);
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
                float ringY = top + RingHeight, yLo = ringY - Chandelier.GrabBelowMax + 0.1f, yHi = ringY - Chandelier.GrabBelowMin - 0.1f;
                // every throw is flown once: where it passes through the grab band's height (x from..to), at most twice
                var flights = new List<Vector4[]>();
                var pumpedOf = new List<bool[]>();
                foreach (float a0 in angles)
                {
                    var sw = Swing(pivot, a0, v, false, top).ToArray();
                    var f = new Vector4[sw.Length];
                    var pu = new bool[sw.Length];
                    for (int i2 = 0; i2 < sw.Length; i2++) { f[i2] = BandPass(sw[i2].c, v, sw[i2].kick, gUp, gDown, yLo, yHi, top); pu[i2] = sw[i2].pumped; }
                    flights.Add(f); pumpedOf.Add(pu);
                }
                float bestX = float.NaN; int bestScore = 0; Vector2 bestAt = Vector2.zero;
                for (float nx = rings[k - 1] + 5f; nx <= rings[k - 1] + v * 2.5f; nx += 0.5f)
                {
                    float gx0 = nx - Chandelier.GrabDx + 0.1f, gx1 = nx + Chandelier.GrabDx - 0.1f;
                    int score = int.MaxValue; Vector2 midAt = Vector2.zero;
                    bool plainReaches = false;
                    for (int s2 = 0; s2 < flights.Count; s2++)
                    {
                        int n = 0;
                        var hits = new List<float>();
                        for (int i2 = 0; i2 < flights[s2].Length; i2++)
                        {
                            var b4 = flights[s2][i2];
                            float at = float.NaN;
                            if (b4.x < gx1 && b4.y > gx0) at = Mathf.Max(b4.x, gx0);
                            else if (b4.z < gx1 && b4.w > gx0) at = Mathf.Max(b4.z, gx0);
                            if (float.IsNaN(at)) continue;
                            if (!pumpedOf[s2][i2]) { plainReaches = true; continue; }
                            n++; hits.Add(at);
                        }
                        score = Mathf.Min(score, n);
                        if (s2 == flights.Count / 2 && hits.Count > 0) midAt = new Vector2(hits[hits.Count / 2], (yLo + yHi) * 0.5f);
                    }
                    // the next ring is reached only after swinging back and forth once (the pumped throw)
                    if (plainReaches) score = 0;
                    if (score > bestScore) { bestScore = score; bestX = nx; bestAt = midAt; }
                }
                if (bestScore < 15) break;   // a fair window to let go (0.3 s or more)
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
            below.reserved.Add(new Vector2(hx - 1f, hx + v * 1.3f + 8f));
        }

        /// <summary>A blue mirror on `L` at mx to floor `T`, with the spot it sends you to kept clear. Returns mx.</summary>
        float PlanMirrorEscape(Lane L, Lane T, float mx)
        {
            if (L == null || T == null) return 0f;
            float v = SpeedAt(Dist(mx));
            if (!T.Covers(mx - 1f, mx + v * 0.7f + 6f) || !L.Covers(mx - 4f, mx + v * 0.8f + 4f)) return 0f;
            L.forcedMirror = mx;
            L.mirrorTo = T;
            T.reserved.Add(new Vector2(mx, mx + v * 0.7f + 6f));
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
            float takeoff = e0 - 0.35f;
            HintPress(takeoff, PlanHold(v, takeoff, e1 + 1f, 0f, -1f, 0f, e1));
            Feat(L, new Vector2(x, e1 + reach * 0.6f));
            return end;
        }

        /// <summary>The Dark Mage spirit on an upper floor: it starts a little before a hole you can drop through or a blue
        /// mirror down (the escape: don't jump it). One per track.</summary>
        void TrySpirit(Lane L)
        {
            if (!castleAction || castleSpirits >= 1 || L == null) return;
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
