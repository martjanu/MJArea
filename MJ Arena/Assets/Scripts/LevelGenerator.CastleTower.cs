using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    // =====================================================================
    // DARK MAGE CASTLE: the newest ideas, PRACTICE only for now (`castleNew`; no bots are taught them yet):
    // the library tower before the straight, bridges with cracked bricks. (Chandeliers that throw the way they lean,
    // lifts sinking into the spikes and axes sweeping along the floor are switched on in their own makers.)
    // =====================================================================
    public partial class LevelGenerator
    {
        bool towerDone, spiritDone;
        /// <summary>The tower is built this far (m) before the castle ends (the straight's 500 m sprint follows it).</summary>
        const float TowerBefore = 85f;
        /// <summary>A tower throw needs this many moments (0.02 s each) that reach the next chandelier, however you came in.</summary>
        const int TowerWindow = 12;

        // ---------- the library tower ----------

        /// <summary>
        /// A tall shaft with spiked walls and spikes at the bottom, its back wall full of bookshelves: chandeliers hang in
        /// it zigzag, each higher than the last. Jump into the first, then let go leaning the right way (right, left,
        /// right...) into the next, and from the top one onto the ledge on the right, high above the floor. Every next
        /// chandelier hangs where the throws from the one before fly into its reach (the runner's own swing and throw
        /// maths). False = no tower fits (nothing built).
        /// </summary>
        bool BuildTower()
        {
            float x0 = cursorX, v = SpeedAt(Dist(x0)), top0 = LaneTop(0);
            float gUp = runner.GravityUp, gDown = runner.GravityDown;
            float px1 = x0 + v * 0.8f + 4f;
            const float swingRoom = 5.1f;   // a ring this far from a wall: a full swing (65 deg, 3.6 m) + body + its spikes never touch it
            float shaftL = px1 - swingRoom, shaftR = px1 + swingRoom * 2f + 4.5f;   // (rings zigzag in a 4.5 m band)
            float exitTop = LaneTop(2) + 3.5f, pitTop = top0 - 2.6f, ledgeLen = v * 0.9f + 6f;
            var rings = new List<Vector3> { new Vector3(px1, top0 + RingHeight, 1f) };   // x, ring height, which way it throws
            var angles = new List<float>(GrabAngles);
            float inSign = 1f;
            bool done = false;
            int last = -1;
            for (int k = 0; k < 9 && !done; k++)
            {
                var r = rings[k];
                int dir = (int)r.z;
                var pivot = new Vector2(r.x, r.y + Chandelier.Rope);
                // high enough: from a right-throwing ring try the way out. The top chandelier throws like any other
                // (your running speed + its swing): EVERY forward throw goes over the right wall, onto the ledge or
                // past it down onto the floor
                if (dir > 0 && r.y + 7f >= exitTop)
                {
                    bool all = true;
                    foreach (float a0 in angles)
                    {
                        int n = 0;
                        foreach (var st in Swing(pivot, a0, v, false, pitTop, false, inSign))
                        {
                            if (st.dir <= 0) continue;
                            if (!OverTheWall(st, shaftR, shaftR + 0.8f, exitTop, pitTop, gUp, gDown)) { all = false; break; }
                            n++;
                        }
                        if (!all || n < 20) { all = false; break; }
                    }
                    if (all) { done = true; last = k; break; }
                }
                // every throw that way, flown once
                var paths = new List<List<Vector2>>();
                var variant = new List<int>();
                for (int vi = 0; vi < angles.Count; vi++)
                    foreach (var st in Swing(pivot, angles[vi], v, false, pitTop, true, inSign))
                        if (st.dir == dir) { paths.Add(Fly(st, gUp, gDown, pitTop)); variant.Add(vi); }
                // the next ring: as high as it can be with a fair window for every way of coming in
                float bestX = float.NaN, bestY = 0f; int bestScore = 0; Vector2 bestAt = Vector2.zero;
                for (float dy = 5f; dy >= 1f && float.IsNaN(bestX); dy -= 0.5f)
                    for (float dx = 3f; dx <= 9f; dx += 0.5f)
                    {
                        float nx = r.x + dir * dx, ny = r.y + dy;
                        if (nx < shaftL + swingRoom || nx > shaftR - swingRoom) continue;
                        var count = new int[angles.Count];
                        var hits = new List<Vector2>();
                        for (int i = 0; i < paths.Count; i++)
                            foreach (var p in paths[i])
                            {
                                float below = ny - p.y;
                                if (Mathf.Abs(p.x - nx) < ChainGrabDx - 0.1f && below > Chandelier.GrabBelowMin + 0.1f && below < ChainGrabBelow - 0.1f)
                                {
                                    count[variant[i]]++;
                                    if (variant[i] == angles.Count / 2) hits.Add(p);
                                    break;
                                }
                            }
                        int score = int.MaxValue;
                        foreach (int c in count) score = Mathf.Min(score, c);
                        if (score >= TowerWindow && score > bestScore && hits.Count > 0)
                        {
                            bestScore = score; bestX = nx; bestY = ny; bestAt = hits[hits.Count / 2];
                        }
                    }
                if (float.IsNaN(bestX)) return false;
                // how the runner meets the next ring: its angle on that rope, give or take a little, flying that way
                Vector2 d = bestAt - new Vector2(bestX, bestY + Chandelier.Rope);
                float th = Mathf.Atan2(d.x, -d.y) * Mathf.Rad2Deg;
                angles = new List<float> { th - 6f, th, th + 6f };
                inSign = dir;
                rings.Add(new Vector3(bestX, bestY, -dir));
            }
            if (!done) return false;

            // where the drop off the ledge comes down (it's high: almost a second in the air), then straight on
            float end = shaftR + 0.8f + ledgeLen + v * Mathf.Sqrt(2f * (exitTop - top0) / gDown) + 5f;
            // and from that landing to the straight just plain floor: nothing under you after the drop (developer: the
            // rest of the castle up to 2000 m got filled with obstacles right where you come down)
            end = Mathf.Max(end, XOf(FlatFromDistance));
            var L0 = NewLane(0, x0, end, true, false);
            CastleFloorPiece(0, x0, px1);
            MakePit(L0, px1, shaftR + 0.8f, true);
            CastleFloorPiece(0, shaftR + 0.8f, end);
            float wallTop = exitTop + 6f;
            // the walls: the left one starts above the way in, the right one holds the ledge up; spikes on their inner faces
            MakeStone("TowerWall", shaftL - 1.2f, shaftL, wallTop, top0 + RingHeight + 2f, 6, CastleLook.Edge);
            MakeStone("TowerWall", shaftR, shaftR + 0.8f, exitTop, pitTop, 6, CastleLook.Edge);
            WallSpikes(shaftL, top0 + RingHeight + 2.2f, wallTop - 0.3f, 1f);
            WallSpikes(shaftR, pitTop + 0.4f, exitTop - 0.3f, -1f);
            MakeStone("CastleFloor", shaftR, shaftR + ledgeLen, exitTop, exitTop - SlabThick, 2, CastleLook.Edge).AddComponent<CastleSlab>();
            Library(shaftL, shaftR, top0, wallTop);   // (from floor height: not through the floor before the pit)
            // the chandeliers (the last one's throw lands on the ledge)
            Chandelier next = null;
            for (int i = rings.Count - 1; i >= 0; i--)
            {
                var r = rings[i];
                var ch = MakeChandelier(r.x, r.y - RingHeight, false, shaftR, shaftR + ledgeLen, exitTop);
                ch.swingOnly = i != last;   // (the top one throws like any other: over the wall)
                ch.floorTop = pitTop;
                ch.next = next;
                if (i > 0) { ch.grabDx = ChainGrabDx; ch.grabBelowMax = ChainGrabBelow; }
                next = ch;
            }
            TagLane(0);
            HintPress(px1 - 0.5f - v * 0.22f, FullHold);   // bots: jump into the first one (they time every throw themselves)
            CastleSection(L0, x0 + 1f, shaftR + ledgeLen);
            towerDone = true;
            cursorX = end;
            return true;
        }

        /// <summary>Does this throw pass over the wall [w0, w1] (top wTop) - landing on top of it, on the ledge or beyond?</summary>
        static bool OverTheWall(SwingThrow st, float w0, float w1, float wTop, float floor, float gUp, float gDown)
        {
            float x = st.c.x, y = st.c.y, vy = st.kick;
            for (int i = 0; i < 400; i++)
            {
                vy -= (vy < 0f ? gDown : gUp) * 0.01f;
                y += vy * 0.01f;
                x += st.vx * 0.01f;
                float feet = y - 0.9f;
                if (x + 0.3f >= w0 && x - 0.3f <= w1 && feet < wTop + 0.1f) return false;   // into the wall (its spikes)
                if (x - 0.3f > w1) return true;                                               // over it
                if (feet < floor) return false;
            }
            return false;
        }

        /// <summary>The path of a throw (every 0.02 s) until it is down in the pit.</summary>
        static List<Vector2> Fly(SwingThrow st, float gUp, float gDown, float floor)
        {
            var pts = new List<Vector2>();
            float x = st.c.x, y = st.c.y, vy = st.kick;
            for (int i = 0; i < 300; i++)
            {
                vy -= (vy < 0f ? gDown : gUp) * 0.01f;
                y += vy * 0.01f;
                x += st.vx * 0.01f;
                if ((i & 1) == 1) pts.Add(new Vector2(x, y));
                if (y - 0.9f < floor) break;
            }
            return pts;
        }

        /// <summary>A row of spikes up a wall's face (x), pointing into the shaft (side +1 = to the right).</summary>
        void WallSpikes(float x, float y0, float y1, float side)
        {
            var go = new GameObject("WallSpikes");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(x, (y0 + y1) * 0.5f, 0f);
            float h = y1 - y0;
            int n = Mathf.Max(1, Mathf.RoundToInt(h / 0.6f));
            var pts = new List<Vector3>();
            for (int i = 0; i <= n; i++)
            {
                float y = -h * 0.5f + i * h / n;
                pts.Add(new Vector3(0f, y));
                if (i < n) pts.Add(new Vector3(side * 0.6f, y + h / n * 0.5f));
            }
            NeonDraw.Line(go.transform, "Spikes", NeonDraw.Hdr(hazardColor, hazardGlow), lineWidth, false, pts.ToArray(), 6);
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(0.42f, h);
            col.offset = new Vector2(side * 0.21f, 0f);
            go.AddComponent<Hazard>();
            Track(go, x + 1f);
        }

        /// <summary>The tower's back wall: shelves full of books (looks only, behind everything).</summary>
        void Library(float x0, float x1, float y0, float y1)
        {
            var go = new GameObject("Library");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(x0, y0, 0f);
            float w = x1 - x0;
            NeonDraw.Fill(go.transform, "Back", new Vector2(w * 0.5f, (y1 - y0) * 0.5f), new Vector2(w, y1 - y0), new Color(0.03f, 0.03f, 0.08f, 1f), 0);
            Color plank = NeonDraw.Hdr(CastleLook.Wood, 0.7f, 0.7f);
            var spines = new[] { new Color(0.7f, 0.25f, 0.3f), new Color(0.3f, 0.45f, 0.85f), new Color(0.35f, 0.7f, 0.45f), CastleLook.Gold };
            const float shelfH = 1.6f;
            for (float sy = 0.4f; sy < y1 - y0 - 0.5f; sy += shelfH)
            {
                NeonDraw.Line(go.transform, "Shelf", plank, 0.06f, false, new[] { new Vector3(0.2f, sy), new Vector3(w - 0.2f, sy) }, 1);
                // the books: one outline per colour along the shelf (tops of different heights, some leaning gaps)
                var rows = new List<Vector3>[spines.Length];
                for (int c = 0; c < rows.Length; c++) rows[c] = new List<Vector3>();
                for (float bx = 0.4f; bx < w - 0.6f;)
                {
                    float bw = R(0.14f, 0.26f), bh = R(0.75f, 1.25f);
                    int c = rng.Next(0, spines.Length);
                    var l = rows[c];
                    l.Add(new Vector3(bx, sy + 0.04f)); l.Add(new Vector3(bx, sy + bh)); l.Add(new Vector3(bx + bw, sy + bh)); l.Add(new Vector3(bx + bw, sy + 0.04f));
                    bx += bw + (Chance(0.12f) ? R(0.3f, 0.7f) : 0.03f);
                }
                for (int c = 0; c < rows.Length; c++)
                    if (rows[c].Count > 0) NeonDraw.Line(go.transform, "Books", NeonDraw.Hdr(spines[c], 0.55f, 0.55f), 0.035f, false, rows[c].ToArray(), 1);
            }
            Track(go, x1);
        }

        /// <summary>How far before a chandelier at px its pit may start so that a full jump from the pit's edge still
        /// flies into its reach (between 3 and 6 m; 0 = not even 3 m).</summary>
        float GapBeforeRing(float px, float top, float v)
        {
            float ringY = top + RingHeight;
            for (float gap = 6f; gap >= 3f; gap -= 0.5f)
            {
                float take = px - gap - 0.35f;
                for (float dx = px - Chandelier.GrabDx + 0.2f - take; dx <= px + Chandelier.GrabDx - 0.2f - take; dx += 0.1f)
                {
                    float h = FeetAt(FullHold, v, dx);
                    if (h < 0f) break;
                    float below = ringY - (top + 0.92f + h);
                    if (below > Chandelier.GrabBelowMin + 0.15f && below < Chandelier.GrabBelowMax - 0.15f) return gap;
                }
            }
            return 0f;
        }

        // ---------- the Dark Mage spirit of the finish straight ----------

        /// <summary>The spirit on its chair at the straight's start, reading its spell book (FinishSpirit chases you).</summary>
        void MakeFinishSpirit(float x, float top)
        {
            var go = new GameObject("FinishSpirit");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(x, top, 0f);
            Color wood = NeonDraw.Hdr(CastleLook.Wood, 1.6f), gold = NeonDraw.Hdr(CastleLook.Gold, 1.8f);
            // a tall carved chair (looks only)
            var chair = new GameObject("Chair").transform;
            chair.SetParent(go.transform, false);
            NeonDraw.Line(chair, "Back", wood, 0.08f, false, new[] { new Vector3(-0.7f, 0f), new Vector3(-0.7f, 3.2f), new Vector3(-0.45f, 3.5f), new Vector3(-0.2f, 3.2f), new Vector3(-0.2f, 1.1f) }, 4);
            NeonDraw.Line(chair, "Seat", wood, 0.08f, false, new[] { new Vector3(-0.7f, 1.1f), new Vector3(0.7f, 1.1f), new Vector3(0.7f, 0f) }, 4);
            NeonDraw.Line(chair, "Gem", gold, 0.06f, true, new[] { new Vector3(-0.45f, 2.75f), new Vector3(-0.32f, 2.9f), new Vector3(-0.45f, 3.05f), new Vector3(-0.58f, 2.9f) }, 5);
            // the Dark Mage, sitting, the spell book open in front of it with runes rising off the pages
            var vis = new GameObject("Mage");
            vis.transform.SetParent(go.transform, false);
            vis.transform.localScale = new Vector3(1.6f, 1.6f, 1f);
            var sv = vis.AddComponent<StickmanVisual>();
            sv.SetColor(Cosmetics.DarkLight, 2.4f, 0.75f);
            sv.Frozen = StickmanVisual.FrozenPose.Typing;
            var outfit = vis.AddComponent<StickmanOutfit>();
            var look = new Look(0, 0);
            for (int i = 0; i < Cosmetics.Slots; i++) { var s = (CosmeticSlot)i; look[s] = Cosmetics.DarkMage(s); }
            outfit.look = look;
            var book = new GameObject("Book").transform;
            book.SetParent(go.transform, false);
            book.localPosition = new Vector3(0.95f, 1.9f, 0f);
            Color page = NeonDraw.Hdr(CastleLook.Edge, 2f), violet = NeonDraw.Hdr(CastleLook.Violet, 2.2f);
            NeonDraw.Line(book, "Pages", page, 0.05f, false, new[] { new Vector3(-0.45f, 0f), new Vector3(-0.2f, 0.18f), new Vector3(0f, 0.04f), new Vector3(0.2f, 0.18f), new Vector3(0.45f, 0f) }, 7);
            NeonDraw.Line(book, "Cover", violet, 0.06f, false, new[] { new Vector3(-0.5f, -0.06f), new Vector3(0f, -0.12f), new Vector3(0.5f, -0.06f) }, 7);
            var runes = Particles.DarkFlames(book, new Vector3(0f, 0.3f, 0f), 6f, new Vector3(0.6f, 0.1f, 0.01f), 0.8f, 0.14f, 6);
            var m = runes.main; m.startColor = new ParticleSystem.MinMaxGradient(CastleLook.Lucky, CastleLook.Violet);
            var fs = go.AddComponent<FinishSpirit>();
            fs.chairX = x; fs.floorTop = top; fs.endX = XOf(FinishDistance) + 5f;
            Track(go, XOf(FinishDistance) + 10f);
        }

        // ---------- a brick bridge with cracked bricks ----------

        /// <summary>
        /// A bridge of eight bricks over a wide pit (spikes, or the floor below): a cracked brick (cracks across its
        /// face) gives way the moment you touch it, so jump it. Never two cracked ones in a row.
        /// </summary>
        float CrackedBridge(Lane L, float x, float b, bool deadly)
        {
            float v = SpeedAt(Dist(x)), top = L.top;
            float e0 = x + 2f, bw = 1.5f;
            const int n = 8;
            float e1 = e0 + n * bw, end = e1 + 0.5f;
            bool spikes = PickDeadly(L, deadly);
            if (end + v * 0.5f > b - 1f || !L.Free(x, e1 + v * 0.8f + 2f)) return x;
            if (!spikes && !LowerFree(lanes[L.ln - 1], e0, e1, v)) { if (!deadly) return x; spikes = true; }
            // which bricks are cracked: the first and the last never (you land / take off there), never two together
            var cracked = new bool[n];
            int count = 0;
            for (int i = 1; i < n - 1; i++)
                if (!cracked[i - 1] && Chance(0.4f)) { cracked[i] = true; count++; }
            if (count == 0) cracked[1 + rng.Next(0, n - 2)] = true;
            CastleFloorPiece(L.ln, x, e0);
            MakePit(L, e0, e1, spikes);
            for (int i = 0; i < n; i++)
            {
                float s0 = e0 + i * bw;
                var brick = MakeStone(cracked[i] ? "CrackedBrick" : "BridgeBrick", s0 + 0.02f, s0 + bw - 0.02f, top, top - 0.5f, 1, cracked[i] ? crumbleColor : CastleLook.Edge);
                if (L.ln > 0) brick.AddComponent<CastleSlab>();
                if (!cracked[i]) continue;
                Color crack = NeonDraw.Hdr(crumbleColor, 2.2f);
                NeonDraw.Line(brick.transform, "Crack", crack, 0.05f, false, new[] { new Vector3(-0.45f, 0.25f), new Vector3(-0.15f, 0f), new Vector3(-0.3f, -0.25f) }, 7);
                NeonDraw.Line(brick.transform, "Crack", crack, 0.05f, false, new[] { new Vector3(0.2f, 0.25f), new Vector3(0.35f, 0.02f), new Vector3(0.12f, -0.2f) }, 7);
                HintJumpOver(s0, s0 + bw, 0.1f);   // bots hop it
                var cp = brick.AddComponent<CrumblePlatform>();
                cp.Id = switchId++;
                cp.delay = 0.05f;   // gone the moment you stand on it
            }
            CastleFloorPiece(L.ln, e1, end);
            Feat(L, new Vector2(x, e1 + v * 0.8f + 2f));
            CastleSection(L, e0, e1);
            return end;
        }
    }
}
