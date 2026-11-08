using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    // Builders: every piece of the track (ground, spikes, orbs, pads, saws, the finish gate...).
    public partial class LevelGenerator
    {

        void Track(GameObject go, float endX)
        {
            pieces.Add(new Piece { go = go, x = go.transform.position.x, endX = endX });
        }

        GameObject MakeBox(string name, float left, float right, float top, float bottom, Color line, float glow)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            float w = right - left, h = top - bottom;
            go.transform.position = new Vector3(left + w * 0.5f, bottom + h * 0.5f, 0f);
            var col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(w, h);
            NeonDraw.Fill(go.transform, "Fill", Vector2.zero, new Vector2(w, h), groundFill, 0);
            NeonDraw.Line(go.transform, "Outline", NeonDraw.Hdr(line, glow), lineWidth, true, NeonDraw.RectPoints(Vector2.zero, new Vector2(w, h)), 5);
            Track(go, right);
            return go;
        }

        /// <summary>The outline of a strip of spikes (height `sh`, negative = hanging down). In the DARK MAGE theme
        /// each spike is a small flame - the same size, so it's exactly as dangerous as a spike.</summary>
        public static Vector3[] SpikePoints(int count, float sw, float sh, bool flame)
        {
            if (!flame)
            {
                var pts = new Vector3[count * 2 + 1];
                for (int i = 0; i < pts.Length; i++) pts[i] = new Vector3(i * sw * 0.5f, (i % 2 == 1) ? sh : 0f);
                return pts;
            }
            var pf = new Vector3[count * 4 + 1];
            for (int i = 0; i < count; i++)
            {
                float x = i * sw;
                pf[i * 4] = new Vector3(x, 0f);
                pf[i * 4 + 1] = new Vector3(x + sw * 0.18f, sh * 0.5f);
                pf[i * 4 + 2] = new Vector3(x + sw * 0.62f, sh);          // the tip leans a little, like a flickering flame
                pf[i * 4 + 3] = new Vector3(x + sw * 0.72f, sh * 0.35f);
            }
            pf[count * 4] = new Vector3(count * sw, 0f);
            return pf;
        }

        /// <summary>SPARTAN theme: a row of little soldiers holding spears up - each spear tip exactly where a spike tip
        /// was (`dir` -1 = hanging from a ceiling: just the spears, points down).</summary>
        void Soldiers(Transform parent, int count, float sw, float sh, float dir) { DrawSoldiers(parent, count, sw, sh, dir, lineWidth, hazardGlow); }

        public static void DrawSoldiers(Transform parent, int count, float sw, float sh, float dir, float lineWidth, float hazardGlow)
        {
            Color gold = NeonDraw.Hdr(Cosmetics.SpartaGold, hazardGlow), red = NeonDraw.Hdr(Cosmetics.SpartaRed, 2f), bronze = NeonDraw.Hdr(Cosmetics.Bronze, 1.8f);
            for (int i = 0; i < count; i++)
            {
                float cx = i * sw + sw * 0.5f;
                // the spear: shaft and a gold leaf tip ending at the spike's point
                NeonDraw.Line(parent, "Spear", bronze, lineWidth * 0.7f, false, new[] { new Vector3(cx, 0f), new Vector3(cx, dir * sh * 0.72f) }, 6);
                NeonDraw.Line(parent, "Tip", gold, lineWidth * 0.8f, true,
                    new[] { new Vector3(cx, dir * sh * 0.7f), new Vector3(cx + 0.07f, dir * sh * 0.82f), new Vector3(cx, dir * sh), new Vector3(cx - 0.07f, dir * sh * 0.82f) }, 6);
                if (dir < 0f) continue;
                // the soldier beside it: body, arm to the spear, helmet with a red crest
                float sx = cx - 0.14f;
                NeonDraw.Line(parent, "Soldier", bronze, lineWidth * 0.7f, false,
                    new[] { new Vector3(sx - 0.06f, 0f), new Vector3(sx, 0.14f), new Vector3(sx + 0.06f, 0f), new Vector3(sx, 0.14f), new Vector3(sx, 0.3f), new Vector3(cx, 0.24f) }, 6);
                NeonDraw.Line(parent, "Helmet", gold, lineWidth * 0.7f, true, NeonDraw.CirclePoints(new Vector2(sx, 0.36f), 0.06f, 8), 6);
                NeonDraw.Line(parent, "Crest", red, lineWidth * 0.8f, false, new[] { new Vector3(sx + 0.05f, 0.42f), new Vector3(sx, 0.46f), new Vector3(sx - 0.07f, 0.42f) }, 6);
            }
        }

        GameObject MakeSpikes(float left, float top, int count)
        {
            const float sw = 0.6f, sh = 0.7f;
            var go = new GameObject("Spikes");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(left, top, 0f);

            if (TrackSkins.SoldierSpikes) Soldiers(go.transform, count, sw, sh, 1f);
            else
            {
                var spikes = NeonDraw.Line(go.transform, "Spikes", NeonDraw.Hdr(hazardColor, hazardGlow), lineWidth, false, SpikePoints(count, sw, sh, TrackSkins.FlameSpikes), 6);
                if (TrackSkins.FlameSpikes) spikes.gameObject.AddComponent<FlameFlicker>();
            }

            float w = count * sw;
            // DARK MAGE: the flame spikes really burn (looks only - the hit box is the same)
            if (TrackSkins.FlameSpikes) Particles.DarkFlames(go.transform, new Vector3(w * 0.5f, 0.3f, 0f), 4f * count, new Vector3(w, 0.3f, 0.01f), 1f, 0.3f, 7);
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(Mathf.Max(0.2f, w - 0.25f), sh * 0.6f);
            col.offset = new Vector2(w * 0.5f, sh * 0.3f);
            go.AddComponent<Hazard>();
            Track(go, left + w);
            return go;
        }

        /// <summary>Spikes hanging down from a ceiling slab (bottom of the spikes' base at baseY).</summary>
        void MakeCeilingSpikes(float left, float right, float baseY, bool withSlab = true)
        {
            const float sw = 0.6f, sh = 0.7f;
            int count = Mathf.Max(1, Mathf.FloorToInt((right - left) / sw));
            float w = count * sw;
            if (withSlab) MakeBox("CeilingSlab", left, left + w, baseY + 0.8f, baseY, groundLine, groundGlow);
            var go = new GameObject("CeilingSpikes");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(left, baseY, 0f);
            if (TrackSkins.SoldierSpikes) Soldiers(go.transform, count, sw, sh, -1f);
            else
            {
                var spikes = NeonDraw.Line(go.transform, "Spikes", NeonDraw.Hdr(hazardColor, hazardGlow), lineWidth, false, SpikePoints(count, sw, -sh, TrackSkins.FlameSpikes), 6);
                if (TrackSkins.FlameSpikes) spikes.gameObject.AddComponent<FlameFlicker>();
            }
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(Mathf.Max(0.2f, w - 0.25f), sh * 0.6f);
            col.offset = new Vector2(w * 0.5f, -sh * 0.3f);
            go.AddComponent<Hazard>();
            Track(go, left + w);
        }

        void MakeOrb(Vector2 center, bool explosive = false)
        {
            var go = new GameObject(explosive ? "PinkOrb" : "JumpOrb");
            go.transform.SetParent(transform, false);
            go.transform.position = center;
            var ring = new GameObject("Ring");
            ring.transform.SetParent(go.transform, false);
            Color c = NeonDraw.Hdr(explosive ? hazardColor : orbColor, explosive ? hazardGlow : padGlow);
            NeonDraw.Line(ring.transform, "Outer", c, lineWidth, true, NeonDraw.CirclePoints(Vector2.zero, 0.45f, 18), 7);
            NeonDraw.Line(ring.transform, "Inner", c, lineWidth * 0.7f, true, NeonDraw.CirclePoints(Vector2.zero, 0.22f, 4), 7);
            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 1.1f;
            go.AddComponent<JumpOrb>().explosive = explosive;
            Track(go, center.x + 1f);
        }

        void MakeButton(float left, float top, float w, ButtonSwitch.Kind kind, Transform target, Collider2D targetCol, Color color, float targetX)
        {
            var go = new GameObject(kind == ButtonSwitch.Kind.OpenDoor ? "DoorButton" : "SpikeButton");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(left + w * 0.5f, top, 0f);
            Color c = NeonDraw.Hdr(color, padGlow);
            NeonDraw.Line(go.transform, "Base", c, lineWidth, false, new[] { new Vector3(-w * 0.5f, 0.02f), new Vector3(w * 0.5f, 0.02f) }, 6);
            var cap = new GameObject("Cap");
            cap.transform.SetParent(go.transform, false);
            NeonDraw.Fill(cap.transform, "Fill", new Vector2(0f, 0.12f), new Vector2(w * 0.7f, 0.2f), groundFill, 1);
            NeonDraw.Line(cap.transform, "Outline", c, lineWidth, true, NeonDraw.RectPoints(new Vector2(0f, 0.12f), new Vector2(w * 0.7f, 0.2f)), 6);
            // thin line on the ground showing what the button is connected to
            NeonDraw.Line(go.transform, "Link", NeonDraw.Hdr(color, 0.7f, 0.45f), lineWidth * 0.5f, false,
                new[] { new Vector3(w * 0.5f, 0.06f), new Vector3(targetX - (left + w * 0.5f), 0.06f) }, 3);
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(w * 0.8f, 0.3f);
            col.offset = new Vector2(0f, 0.15f);
            var sw = go.AddComponent<ButtonSwitch>();
            sw.Id = switchId++;
            sw.kind = kind;
            sw.cap = cap.transform;
            sw.target = target;
            sw.targetCollider = targetCol;
            sw.Setup();
            Track(go, Mathf.Max(left + w, targetX + 1f));
        }

        void MakeSpeedPad(float left, float top, float w)
        {
            var go = new GameObject("SpeedPad");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(left + w * 0.5f, top, 0f);
            Color c = NeonDraw.Hdr(speedColor, padGlow);
            NeonDraw.Line(go.transform, "Base", c, lineWidth, false, new[] { new Vector3(-w * 0.5f, 0.03f), new Vector3(w * 0.5f, 0.03f) }, 6);
            var arrows = new GameObject("Arrows");
            arrows.transform.SetParent(go.transform, false);
            for (int i = 0; i < 3; i++)
            {
                float x = -w * 0.3f + i * w * 0.3f;
                NeonDraw.Line(arrows.transform, "Chevron" + i, c, lineWidth, false,
                    new[] { new Vector3(x - 0.12f, 0.12f), new Vector3(x + 0.12f, 0.3f), new Vector3(x - 0.12f, 0.48f) }, 6);
            }
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(w * 0.9f, 0.35f);
            col.offset = new Vector2(0f, 0.175f);
            go.AddComponent<SpeedPad>();
            Track(go, left + w);
        }

        void MakeWind(float left, float right, float top, float height)
        {
            var go = new GameObject("Wind");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(left, top, 0f);
            float w = right - left;
            Color edge = NeonDraw.Hdr(windColor, 0.9f, 0.35f);
            NeonDraw.Line(go.transform, "EdgeL", edge, lineWidth * 0.5f, false, new[] { Vector3.zero, new Vector3(0f, height) }, 3);
            NeonDraw.Line(go.transform, "EdgeR", edge, lineWidth * 0.5f, false, new[] { new Vector3(w, 0f), new Vector3(w, height) }, 3);
            Color streak = NeonDraw.Hdr(windColor, 1.4f, 0.7f);
            int n = Mathf.Clamp(Mathf.RoundToInt(w * 1.5f), 3, 14);
            for (int i = 0; i < n; i++)
            {
                var st = new GameObject("Streak" + i);
                st.transform.SetParent(go.transform, false);
                st.transform.localPosition = new Vector3(w * (i + 0.5f) / n, R(0f, height), 0f);
                NeonDraw.Line(st.transform, "Line", streak, lineWidth * 0.6f, false, new[] { Vector3.zero, new Vector3(0f, 0.6f) }, 4);
            }
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(w, height);
            col.offset = new Vector2(w * 0.5f, height * 0.5f);
            go.AddComponent<WindZone2D>().Setup(height - 0.6f);
            Track(go, right);
        }

        /// <summary>Gravity gate. On the floor it flips you up; hanging from the ceiling it brings you back down.</summary>
        void MakeGravityGate(float x, float surfaceY, bool toCeiling)
        {
            const float w = 0.8f, h = 0.9f;   // half the runner's height: easy to jump over when you must avoid it
            var go = new GameObject(toCeiling ? "GravityGateUp" : "GravityGateDown");
            go.transform.SetParent(transform, false);
            float cy = toCeiling ? surfaceY + h * 0.5f : surfaceY - h * 0.5f;
            go.transform.position = new Vector3(x + w * 0.5f, cy, 0f);
            Color c = NeonDraw.Hdr(gravityColor, padGlow);
            var pts = new Vector3[20];
            for (int i = 0; i < pts.Length; i++)
            {
                float a = i * Mathf.PI * 2f / pts.Length;
                pts[i] = new Vector3(Mathf.Cos(a) * w * 0.5f, Mathf.Sin(a) * h * 0.5f);
            }
            NeonDraw.Line(go.transform, "Ring", c, lineWidth, true, pts, 6);
            var arrow = new GameObject("Arrow");
            arrow.transform.SetParent(go.transform, false);
            float d = toCeiling ? 1f : -1f;
            NeonDraw.Line(arrow.transform, "Head", c, lineWidth, false,
                new[] { new Vector3(-0.2f, -0.1f * d), new Vector3(0f, 0.15f * d), new Vector3(0.2f, -0.1f * d) }, 6);
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(w, h);
            go.AddComponent<GravityGate>().flipToCeiling = toCeiling;
            Track(go, x + w);
        }

        void MakePatrolSaw(Vector2 center, float radius, float amplitude)
        {
            var go = MakeSawObject(center, radius);
            var body = go.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            go.AddComponent<MovingPlatform>().Init(center, new Vector2(amplitude, 0f), R(1.8f, 2.6f), R(0f, 1f));
            // little rail so it reads as a moving obstacle
            var rail = new GameObject("SawRail");
            rail.transform.SetParent(transform, false);
            rail.transform.position = new Vector3(center.x, center.y - radius * 0.8f + 0.06f, 0f);
            NeonDraw.Line(rail.transform, "Line", NeonDraw.Hdr(hazardColor, 0.8f, 0.5f), lineWidth * 0.6f, false,
                new[] { new Vector3(-amplitude, 0f), new Vector3(amplitude, 0f) }, 4);
            Track(rail, center.x + amplitude + radius);
            Track(go, center.x + amplitude + radius);
        }

        void MakeJumpPad(float left, float top)
        {
            const float w = 1.2f, h = 0.25f;
            var go = new GameObject("JumpPad");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(left + w * 0.5f, top, 0f);
            Color c = NeonDraw.Hdr(padColor, padGlow);
            NeonDraw.Fill(go.transform, "Fill", new Vector2(0f, h * 0.5f), new Vector2(w, h), groundFill, 1);
            NeonDraw.Line(go.transform, "Outline", c, lineWidth, true, NeonDraw.RectPoints(new Vector2(0f, h * 0.5f), new Vector2(w, h)), 6);
            var arrows = new GameObject("Arrows");
            arrows.transform.SetParent(go.transform, false);
            for (int i = 0; i < 2; i++)
            {
                float y = 0.5f + i * 0.35f;
                NeonDraw.Line(arrows.transform, "Arrow" + i, c, lineWidth, false,
                    new[] { new Vector3(-0.3f, y), new Vector3(0f, y + 0.25f), new Vector3(0.3f, y) }, 6);
            }
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(w * 0.9f, 0.35f);      // only the pad surface: any jump clears it (needed to avoid the pad)
            col.offset = new Vector2(0f, 0.175f);
            go.AddComponent<JumpPad>();
            Track(go, left + w);
        }

        void MakeSaw(Vector2 center, float radius, float bobAmplitude)
        {
            var go = MakeSawObject(center, radius);
            if (bobAmplitude > 0f)
            {
                var body = go.AddComponent<Rigidbody2D>();
                body.bodyType = RigidbodyType2D.Kinematic;
                go.AddComponent<MovingPlatform>().Init(center, new Vector2(0f, bobAmplitude), R(1.6f, 2.4f), R(0f, 1f));
            }
            Track(go, center.x + radius);
        }

        GameObject MakeSawObject(Vector2 center, float radius)
        {
            var go = new GameObject("Saw");
            go.transform.SetParent(transform, false);
            go.transform.position = center;

            var blade = new GameObject("Blade");
            blade.transform.SetParent(go.transform, false);
            const int teeth = 12;
            var pts = new Vector3[teeth * 2];
            for (int i = 0; i < pts.Length; i++)
            {
                float a = i * Mathf.PI * 2f / pts.Length;
                float r = (i % 2 == 0) ? radius : radius * 0.75f;
                pts[i] = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
            }
            Color c = NeonDraw.Hdr(hazardColor, hazardGlow);
            NeonDraw.Line(blade.transform, "Teeth", c, lineWidth, true, pts, 6);
            NeonDraw.Line(blade.transform, "Hub", c, lineWidth, true, NeonDraw.CirclePoints(Vector2.zero, radius * 0.25f, 10), 6);
            blade.AddComponent<Spinner>().degreesPerSecond = -400f;
            if (TrackSkins.SoldierSpikes)
            {
                // SPARTAN: a spinning round shield, its edge set with spear tips (the teeth above)
                NeonDraw.Line(blade.transform, "Disc", NeonDraw.Hdr(Cosmetics.SpartaRed, 1.8f), radius * 0.7f, true, NeonDraw.CirclePoints(Vector2.zero, radius * 0.35f, 16), 5);
                NeonDraw.Line(blade.transform, "Lambda", NeonDraw.Hdr(Cosmetics.SpartaGold, 2.4f), lineWidth, false,
                    new[] { new Vector3(-radius * 0.3f, -radius * 0.3f), new Vector3(0f, radius * 0.35f), new Vector3(radius * 0.3f, -radius * 0.3f) }, 6);
            }

            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = radius * 0.8f;
            go.AddComponent<Hazard>();
            return go;
        }

        /// <summary>The finish: a tall black-and-white checkered gate with a "FINISH" banner on top.</summary>
        void MakeFinishLine(float x)
        {
            var go = new GameObject("FinishLine");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(x, GroundTop, 0f);
            const float sq = 0.5f, gateH = 8f;
            int cols = 3, rows = Mathf.RoundToInt(gateH / sq);
            bool dark = TrackSkins.FlameSpikes || castle;   // DARK MAGE theme / the castle: a dark-blue / violet gate burning with dark flames
            var white = dark ? new Color(0.35f, 0.3f, 0.85f, 0.95f) : new Color(0.95f, 0.95f, 1f, 0.95f);
            var black = dark ? new Color(0.05f, 0.06f, 0.2f, 0.95f) : new Color(0.03f, 0.03f, 0.06f, 0.95f);
            for (int c = 0; c < cols; c++)
                for (int r = 0; r < rows; r++)
                    NeonDraw.Fill(go.transform, "Check", new Vector2((c - (cols - 1) * 0.5f) * sq, sq * 0.5f + r * sq), new Vector2(sq, sq), (c + r) % 2 == 0 ? white : black, 3);
            var gold = NeonDraw.Hdr(dark ? Cosmetics.DarkLight : MJArena.UI.NeonUI.Yellow, 2.4f);
            float hw = cols * sq * 0.5f;
            if (dark)
                for (int side = -1; side <= 1; side += 2)   // the poles burn
                    Particles.DarkFlames(go.transform, new Vector3(side * (hw + 0.3f), (gateH + 1.6f) * 0.5f, 0f), 18f, new Vector3(0.3f, gateH + 1.6f, 0.01f), 1f, 0.45f, 9);
            NeonDraw.Line(go.transform, "Frame", gold, 0.08f, true, NeonDraw.RectPoints(new Vector2(0f, gateH * 0.5f), new Vector2(cols * sq, gateH)), 8);
            // poles either side and the banner across the top
            NeonDraw.Line(go.transform, "PoleL", gold, 0.12f, false, new[] { new Vector3(-hw - 0.3f, 0f, 0f), new Vector3(-hw - 0.3f, gateH + 1.6f, 0f) }, 8);
            NeonDraw.Line(go.transform, "PoleR", gold, 0.12f, false, new[] { new Vector3(hw + 0.3f, 0f, 0f), new Vector3(hw + 0.3f, gateH + 1.6f, 0f) }, 8);
            NeonDraw.Fill(go.transform, "Banner", new Vector2(0f, gateH + 1f), new Vector2(cols * sq + 0.6f + 2.4f, 1.1f), MJArena.UI.NeonUI.Alpha(dark ? new Color(0.55f, 0.4f, 1f) : MJArena.UI.NeonUI.Yellow, 0.22f), 7);
            NeonDraw.Line(go.transform, "BannerEdge", gold, 0.07f, true, NeonDraw.RectPoints(new Vector2(0f, gateH + 1f), new Vector2(cols * sq + 0.6f + 2.4f, 1.1f)), 8);
            // "FINISH" written with line strokes on the banner
            Letters(go.transform, "FINISH", new Vector2(-1.45f, gateH + 0.72f), 0.42f, 0.56f, gold);
            if (castle) CastleGate(go.transform, gateH);
            if (spartaLook) SpartaGate(go.transform, gateH);
            Track(go, x + 2f);
        }

        /// <summary>Very small block-letter writer (F I N S H and a few more) for signs on the track.</summary>
        static void Letters(Transform parent, string text, Vector2 at, float w, float h, Color c)
        {
            float x = at.x;
            foreach (char ch in text)
            {
                System.Collections.Generic.List<Vector3[]> strokes = new System.Collections.Generic.List<Vector3[]>();
                switch (ch)
                {
                    case 'F': strokes.Add(new[] { new Vector3(0, 0), new Vector3(0, h), new Vector3(w, h) }); strokes.Add(new[] { new Vector3(0, h * 0.5f), new Vector3(w * 0.8f, h * 0.5f) }); break;
                    case 'I': strokes.Add(new[] { new Vector3(w * 0.5f, 0), new Vector3(w * 0.5f, h) }); break;
                    case 'N': strokes.Add(new[] { new Vector3(0, 0), new Vector3(0, h), new Vector3(w, 0), new Vector3(w, h) }); break;
                    case 'S': strokes.Add(new[] { new Vector3(w, h), new Vector3(0, h), new Vector3(0, h * 0.5f), new Vector3(w, h * 0.5f), new Vector3(w, 0), new Vector3(0, 0) }); break;
                    case 'H': strokes.Add(new[] { new Vector3(0, 0), new Vector3(0, h) }); strokes.Add(new[] { new Vector3(w, 0), new Vector3(w, h) }); strokes.Add(new[] { new Vector3(0, h * 0.5f), new Vector3(w, h * 0.5f) }); break;
                }
                foreach (var st in strokes)
                {
                    for (int i = 0; i < st.Length; i++) st[i] += new Vector3(x, at.y, 0f);
                    NeonDraw.Line(parent, "L", c, 0.06f, false, st, 9);
                }
                x += w * (ch == 'I' ? 0.9f : 1.35f);
            }
        }

        MysteryBox MakeMysteryBox(Vector2 center)
        {
            var go = new GameObject("MysteryBox");
            go.transform.SetParent(transform, false);
            go.transform.position = center;
            var body = new GameObject("Body");
            body.transform.SetParent(go.transform, false);
            TrackSkins.DrawBox(body.transform, Cosmetics.Mine[CosmeticSlot.Boxes], groundFill, lineWidth);   // your BOXES style
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(0.95f, 0.95f);
            var box = go.AddComponent<MysteryBox>();
            Track(go, center.x + 1f);
            return box;
        }
    }
}
