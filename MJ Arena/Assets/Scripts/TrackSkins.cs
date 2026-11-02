using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// The OBSTACLES tab: how the track looks on your own screen - the mystery boxes and a colour theme for
    /// everything else. Shapes and positions never change, so the race stays the same for everyone.
    /// </summary>
    public static class TrackSkins
    {
        /// <summary>The colours of one obstacle theme.</summary>
        public struct Theme
        {
            public Color ground, fill, hazard, moving, crumble, pad, orb, speed, wind, gravity, door;
        }

        static Theme? defaults;

        static Theme T(Color g, Color f, Color h, Color m, Color cr, Color p, Color o, Color s, Color w, Color gr, Color d)
        {
            return new Theme { ground = g, fill = f, hazard = h, moving = m, crumble = cr, pad = p, orb = o, speed = s, wind = w, gravity = gr, door = d };
        }

        static Color C(float r, float g, float b) { return new Color(r, g, b); }

        static Theme? Preset(int style)
        {
            switch (style)
            {
                case 1: return T(C(1f, 0.45f, 0.15f), C(0.12f, 0.04f, 0.03f), C(1f, 0.85f, 0.2f), C(1f, 0.3f, 0.1f), C(0.9f, 0.25f, 0.1f), C(1f, 0.6f, 0.1f), C(1f, 0.9f, 0.4f), C(1f, 0.5f, 0.2f), C(1f, 0.7f, 0.5f), C(1f, 0.3f, 0.5f), C(1f, 0.8f, 0.3f));       // LAVA
                case 2: return T(C(0.6f, 0.9f, 1f), C(0.05f, 0.08f, 0.13f), C(0.4f, 0.7f, 1f), C(0.95f, 0.97f, 1f), C(0.7f, 0.85f, 1f), C(0.5f, 1f, 1f), C(1f, 1f, 1f), C(0.3f, 0.9f, 1f), C(0.95f, 0.97f, 1f), C(0.6f, 0.6f, 1f), C(0.6f, 1f, 0.9f));   // ICE
                case 3: return T(C(1f, 0.5f, 0.8f), C(0.12f, 0.05f, 0.1f), C(1f, 0.3f, 0.5f), C(0.5f, 0.9f, 1f), C(1f, 0.8f, 0.4f), C(0.7f, 1f, 0.6f), C(1f, 0.9f, 0.5f), C(0.6f, 0.8f, 1f), C(1f, 0.85f, 0.95f), C(0.8f, 0.5f, 1f), C(0.6f, 1f, 0.7f));   // CANDY
                case 4: return T(C(0.5f, 1f, 0.2f), C(0.04f, 0.09f, 0.04f), C(0.8f, 1f, 0.1f), C(0.3f, 1f, 0.6f), C(0.6f, 0.8f, 0.1f), C(0.9f, 1f, 0.3f), C(0.7f, 1f, 0.4f), C(0.3f, 1f, 0.8f), C(0.7f, 1f, 0.7f), C(0.6f, 0.9f, 0.3f), C(0.4f, 1f, 0.5f));   // TOXIC
                case 5: return T(C(1f, 0.8f, 0.3f), C(0.1f, 0.08f, 0.03f), C(1f, 0.55f, 0.2f), C(1f, 0.95f, 0.6f), C(0.9f, 0.6f, 0.2f), C(1f, 0.9f, 0.4f), C(1f, 1f, 0.7f), C(1f, 0.85f, 0.4f), C(1f, 0.95f, 0.8f), C(1f, 0.7f, 0.3f), C(1f, 0.9f, 0.5f));    // GOLD
                case 6: return T(C(0.2f, 0.6f, 1f), C(0.03f, 0.05f, 0.12f), C(0.2f, 1f, 1f), C(1f, 0.3f, 0.8f), C(0.5f, 0.4f, 1f), C(0.3f, 1f, 0.8f), C(1f, 0.4f, 1f), C(0.3f, 0.8f, 1f), C(0.6f, 0.9f, 1f), C(0.9f, 0.4f, 1f), C(0.3f, 1f, 0.6f));     // CYBER
                case 7: return T(C(0.45f, 0.4f, 0.6f), C(0.03f, 0.03f, 0.05f), C(0.7f, 0.4f, 1f), C(0.6f, 0.6f, 0.8f), C(0.5f, 0.4f, 0.6f), C(0.6f, 0.5f, 1f), C(0.8f, 0.7f, 1f), C(0.5f, 0.6f, 0.9f), C(0.6f, 0.6f, 0.8f), C(0.6f, 0.4f, 0.9f), C(0.5f, 0.7f, 0.8f)); // SHADOW
                case 8: return T(C(1f, 0.4f, 0.8f), C(0.06f, 0.04f, 0.12f), C(1f, 0.9f, 0.2f), C(0.3f, 1f, 0.9f), C(1f, 0.6f, 0.2f), C(0.4f, 1f, 0.4f), C(1f, 1f, 0.3f), C(0.3f, 0.9f, 1f), C(0.9f, 0.9f, 1f), C(1f, 0.4f, 1f), C(0.4f, 1f, 0.6f));      // RETRO
                case 11: return T(C(1f, 0.79f, 0.29f), C(0.12f, 0.06f, 0.04f), C(1f, 0.85f, 0.4f), C(0.8f, 0.5f, 0.2f), C(0.84f, 0.15f, 0.18f), C(1f, 0.6f, 0.2f), C(1f, 0.95f, 0.72f), C(1f, 0.45f, 0.2f), C(1f, 0.8f, 0.6f), C(0.84f, 0.15f, 0.18f), C(1f, 0.79f, 0.29f)); // SPARTAN
                case 10: return T(C(0.3f, 0.45f, 1f), C(0.03f, 0.04f, 0.1f), C(0.45f, 0.78f, 1f), C(0.55f, 0.4f, 1f), C(0.4f, 0.3f, 0.9f), C(0.35f, 0.6f, 1f), C(0.6f, 0.8f, 1f), C(0.4f, 0.7f, 1f), C(0.5f, 0.6f, 1f), C(0.6f, 0.4f, 1f), C(0.45f, 0.78f, 1f)); // DARK MAGE
                case 9: return T(C(0.4f, 0.85f, 0.3f), C(0.04f, 0.07f, 0.03f), C(0.9f, 0.5f, 0.15f), C(0.7f, 0.5f, 0.25f), C(0.6f, 0.4f, 0.2f), C(0.6f, 1f, 0.3f), C(1f, 0.85f, 0.3f), C(0.4f, 1f, 0.6f), C(0.8f, 1f, 0.7f), C(0.5f, 0.8f, 0.4f), C(0.5f, 1f, 0.4f)); // JUNGLE
                default: return null;
            }
        }

        /// <summary>DARK MAGE theme: spikes drawn as small dark flames (same size and place, so still fair).</summary>
        public static bool FlameSpikes { get; private set; }
        /// <summary>SPARTAN theme: spikes drawn as rows of little soldiers with spears up (the tips where the spikes were);
        /// saws as spinning shields.</summary>
        public static bool SoldierSpikes { get; private set; }

        /// <summary>Paints the track in your OBSTACLES theme (called before a track is built).</summary>
        public static void ApplyTheme(LevelGenerator lv)
        {
            if (!defaults.HasValue)
                defaults = T(lv.groundLine, lv.groundFill, lv.hazardColor, lv.movingColor, lv.crumbleColor, lv.padColor, lv.orbColor,
                             lv.speedColor, lv.windColor, lv.gravityColor, lv.doorButtonColor);
            var t = Preset(Cosmetics.Mine[CosmeticSlot.Obstacles]) ?? defaults.Value;
            lv.groundLine = t.ground; lv.groundFill = t.fill; lv.hazardColor = t.hazard; lv.movingColor = t.moving;
            lv.crumbleColor = t.crumble; lv.padColor = t.pad; lv.orbColor = t.orb; lv.speedColor = t.speed;
            lv.windColor = t.wind; lv.gravityColor = t.gravity; lv.doorButtonColor = t.door;
            lv.boxColor = Cosmetics.ColorOf(CosmeticSlot.Boxes, Cosmetics.Mine[CosmeticSlot.Boxes]);
            FlameSpikes = Cosmetics.IsDarkMage(CosmeticSlot.Obstacles, Cosmetics.Mine[CosmeticSlot.Obstacles]);
            SoldierSpikes = Cosmetics.IsSpartan(CosmeticSlot.Obstacles, Cosmetics.Mine[CosmeticSlot.Obstacles]);
        }

        /// <summary>The colours a theme would use (for the customize preview).</summary>
        public static Theme ThemeOf(int style, LevelGenerator lv)
        {
            if (!defaults.HasValue && lv != null) ApplyTheme(lv);
            return Preset(style) ?? (defaults.HasValue ? defaults.Value : T(C(0.45f, 0.35f, 1f), C(0.07f, 0.07f, 0.12f), C(1f, 0.24f, 0.66f),
                C(1f, 0.82f, 0.24f), C(1f, 0.55f, 0.2f), C(0.55f, 1f, 0.3f), C(1f, 0.85f, 0.25f), C(0.13f, 0.9f, 1f), C(0.6f, 0.85f, 1f), C(0.7f, 0.45f, 1f), C(0.4f, 1f, 0.45f)));
        }

        // =====================================================================
        // doors (DOORS row): their own look, separate from the theme; the collider and the lift stay the same
        // =====================================================================

        /// <summary>The door's outline colour and its button's colour in a DOORS style (DEFAULT = the theme's).</summary>
        public static void DoorColors(int style, Color themeDoor, out Color door, out Color button)
        {
            if (Cosmetics.IsDarkMage(CosmeticSlot.Doors, style)) { door = Cosmetics.DarkLight; button = new Color(0.35f, 1f, 0.45f); return; }
            if (Cosmetics.IsSpartan(CosmeticSlot.Doors, style)) { door = Cosmetics.SpartaGold; button = Cosmetics.SpartaGold; return; }
            door = style == 0 ? themeDoor : Cosmetics.ColorOf(CosmeticSlot.Doors, style);
            button = door;
        }

        /// <summary>The details on a door (w wide, h tall, centred on its transform) - they rise with it when it opens.</summary>
        public static void DrawDoor(Transform door, float w, float h, int style)
        {
            Color c = Cosmetics.ColorOf(CosmeticSlot.Doors, style);
            System.Action<Color, float, bool, Vector3[]> L = (col, width, loop, pts) => NeonDraw.Line(door, "Detail", NeonDraw.Hdr(col, 2.2f), width, loop, pts, 6);
            float x0 = -w * 0.5f, x1 = w * 0.5f, y0 = -h * 0.5f, y1 = h * 0.5f;
            if (Cosmetics.IsDarkMage(CosmeticSlot.Doors, style))
            {
                // a castle portcullis: a grid of bars, spikes at the bottom, blue like the Dark Mage trail with light edges
                NeonDraw.Fill(door, "Back", Vector2.zero, new Vector2(w, h), new Color(0.12f, 0.16f, 0.5f, 0.75f), 1);
                Color bar = new Color(0.35f, 0.5f, 1f);
                for (int i = 0; i <= 2; i++) L(bar, 0.07f, false, new[] { new Vector3(x0 + w * i / 2f, y0 - 0.2f), new Vector3(x0 + w * i / 2f, y1) });
                for (float y = y0 + 0.6f; y < y1; y += 0.9f) L(Cosmetics.DarkLight, 0.05f, false, new[] { new Vector3(x0, y), new Vector3(x1, y) });
                for (int i = 0; i <= 2; i++) L(Cosmetics.DarkLight, 0.04f, false, new[] { new Vector3(x0 + w * i / 2f - 0.06f, y0), new Vector3(x0 + w * i / 2f, y0 - 0.25f), new Vector3(x0 + w * i / 2f + 0.06f, y0) });
                return;
            }
            if (Cosmetics.IsSpartan(CosmeticSlot.Doors, style))
            {
                // a bronze city gate with a lambda every couple of metres
                NeonDraw.Fill(door, "Back", Vector2.zero, new Vector2(w, h), new Color(0.45f, 0.25f, 0.08f, 0.85f), 1);
                L(Cosmetics.Bronze, 0.04f, false, new[] { new Vector3(0f, y0), new Vector3(0f, y1) });
                for (float y = y0 + 1f; y < y1 - 0.5f; y += 2f)
                    L(Cosmetics.SpartaGold, 0.04f, false, new[] { new Vector3(-w * 0.35f, y - 0.25f), new Vector3(0f, y + 0.3f), new Vector3(w * 0.35f, y - 0.25f) });
                return;
            }
            switch (style)
            {
                case 1:   // WOODEN planks
                    for (float y = y0 + 0.5f; y < y1; y += 0.5f) L(c, 0.03f, false, new[] { new Vector3(x0, y), new Vector3(x1, y) });
                    break;
                case 2:   // VAULT: round portholes with bolts
                    for (float y = y0 + 1f; y < y1; y += 1.6f) L(c, 0.04f, true, NeonDraw.CirclePoints(new Vector2(0f, y), w * 0.32f, 12));
                    break;
                case 3:   // SLIDING: a seam down the middle, arrows
                    L(c, 0.04f, false, new[] { new Vector3(0f, y0), new Vector3(0f, y1) });
                    for (float y = y0 + 1f; y < y1; y += 2f) L(c, 0.03f, false, new[] { new Vector3(-w * 0.1f, y + 0.12f), new Vector3(-w * 0.35f, y), new Vector3(-w * 0.1f, y - 0.12f) });
                    break;
                case 4:   // CURTAIN folds
                    for (int k = 0; k < 2; k++)
                    {
                        var pts = new Vector3[16];
                        for (int i = 0; i < pts.Length; i++) pts[i] = new Vector3(x0 + w * (0.3f + 0.4f * k) + Mathf.Sin(i * 1.2f) * w * 0.12f, y0 + h * i / 15f, 0f);
                        L(c, 0.03f, false, pts);
                    }
                    break;
                case 5:   // GARAGE shutter slats
                    for (float y = y0 + 0.25f; y < y1; y += 0.25f) L(c, 0.02f, false, new[] { new Vector3(x0, y), new Vector3(x1, y) });
                    break;
                case 6:   // LASER bars
                    for (float y = y0 + 0.4f; y < y1; y += 0.6f) L(c, 0.05f, false, new[] { new Vector3(x0 - 0.1f, y), new Vector3(x1 + 0.1f, y) });
                    break;
                case 7:   // JAIL bars
                    for (int i = 0; i <= 2; i++) L(c, 0.05f, false, new[] { new Vector3(x0 + w * i / 2f, y0), new Vector3(x0 + w * i / 2f, y1) });
                    break;
                case 8:   // ICE WALL cracks
                    L(c, 0.03f, false, new[] { new Vector3(x0, y0 + 1f), new Vector3(0f, y0 + 1.6f), new Vector3(-w * 0.1f, y0 + 2.6f), new Vector3(x1, y0 + 3.2f) });
                    L(c, 0.03f, false, new[] { new Vector3(x1, y0 + 4.5f), new Vector3(0f, y0 + 5f), new Vector3(w * 0.1f, y0 + 6f) });
                    break;
                case 9:   // BOOK: a giant cover with a spine
                    L(c, 0.05f, false, new[] { new Vector3(x0 + 0.08f, y0), new Vector3(x0 + 0.08f, y1) });
                    L(c, 0.03f, true, NeonDraw.RectPoints(new Vector2(0.04f, 0f), new Vector2(w * 0.5f, 1.2f)));
                    break;
            }
        }

        // =====================================================================
        // mystery boxes
        // =====================================================================

        /// <summary>Draws a mystery box in a BOXES style around (0, 0), about 0.8 m across.</summary>
        public static void DrawBox(Transform body, int style, Color fill, float w)
        {
            Color main = Cosmetics.ColorOf(CosmeticSlot.Boxes, style);
            Color c = NeonDraw.Hdr(main, 2.4f);
            System.Action<string, Color, float, bool, Vector3[]> L = (n, col, width, loop, pts) => NeonDraw.Line(body, n, col, width, loop, pts, 9);
            Color gold = NeonDraw.Hdr(new Color(1f, 0.85f, 0.3f), 2.4f), white = NeonDraw.Hdr(Color.white, 2f);
            if (Cosmetics.IsSpartan(CosmeticSlot.Boxes, style))
            {
                // a little gold shield with a lambda, spinning on its vertical axis, a small "?" glow
                var spin = new GameObject("Spin").transform;
                spin.SetParent(body, false);
                spin.gameObject.AddComponent<SpinY>();
                NeonDraw.Line(spin, "Disc", NeonDraw.Hdr(Cosmetics.SpartaRed, 1.8f), 0.36f, true, NeonDraw.CirclePoints(Vector2.zero, 0.18f, 16), 8);
                NeonDraw.Line(spin, "Rim", NeonDraw.Hdr(Cosmetics.SpartaGold, 2.6f), w * 1.2f, true, NeonDraw.CirclePoints(Vector2.zero, 0.38f, 20), 9);
                NeonDraw.Line(spin, "Lambda", NeonDraw.Hdr(Cosmetics.SpartaGold, 2.6f), w, false, new[] { new Vector3(-0.17f, -0.16f), new Vector3(0f, 0.2f), new Vector3(0.17f, -0.16f) }, 9);
                NeonDraw.Line(body, "Q", NeonDraw.Hdr(Cosmetics.HotGold, 2f, 0.7f), w * 0.7f, false, new[] { new Vector3(-0.05f, 0.5f), new Vector3(0f, 0.55f), new Vector3(0.05f, 0.5f), new Vector3(0f, 0.45f), new Vector3(0f, 0.42f) }, 9);
                return;
            }
            if (Cosmetics.IsDarkMage(CosmeticSlot.Boxes, style))
            {
                // an upside-down triangle levitating: it bobs, turns and pulses, an eye-rune inside
                Color dl = NeonDraw.Hdr(Cosmetics.DarkLight, 2.4f);
                var tri = new GameObject("Levitate").transform;
                tri.SetParent(body, false);
                tri.gameObject.AddComponent<Levitate>();
                var pts = new[] { new Vector3(-0.42f, 0.3f), new Vector3(0.42f, 0.3f), new Vector3(0f, -0.42f) };
                NeonDraw.Line(tri, "Fill", NeonDraw.Hdr(Cosmetics.DarkBlue, 1.2f, 0.85f), 0.3f, true, new[] { new Vector3(-0.2f, 0.15f), new Vector3(0.2f, 0.15f), new Vector3(0f, -0.2f) }, 8);
                NeonDraw.Line(tri, "Edge", dl, w, true, pts, 9);
                NeonDraw.Line(tri, "Rune", dl, w * 0.7f, true, NeonDraw.CirclePoints(new Vector2(0f, 0.05f), 0.08f, 10), 9);
                var motes = Particles.Motes(body, Vector3.zero, 6f, 0.45f, Cosmetics.DarkLight, 10);   // a glow round the book
                motes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var mm = motes.main;
                mm.simulationSpace = ParticleSystemSimulationSpace.Local;   // stays with the bobbing book
                motes.Play();
                return;
            }
            switch (style)
            {
                case 1:   // GIFT with a ribbon and a bow
                    NeonDraw.Fill(body, "Fill", new Vector2(0f, -0.05f), new Vector2(0.75f, 0.6f), fill, 8);
                    L("Box", c, w, true, NeonDraw.RectPoints(new Vector2(0f, -0.05f), new Vector2(0.75f, 0.6f)));
                    L("Ribbon", gold, w * 0.8f, false, new[] { new Vector3(0f, -0.35f), new Vector3(0f, 0.25f) });
                    L("Ribbon2", gold, w * 0.8f, false, new[] { new Vector3(-0.375f, -0.05f), new Vector3(0.375f, -0.05f) });
                    L("Bow", gold, w * 0.8f, true, new[] { new Vector3(0f, 0.25f), new Vector3(-0.2f, 0.4f), new Vector3(-0.2f, 0.25f), new Vector3(0f, 0.25f), new Vector3(0.2f, 0.4f), new Vector3(0.2f, 0.25f) });
                    break;
                case 2:   // CHEST with a round lid and a lock
                    NeonDraw.Fill(body, "Fill", new Vector2(0f, -0.1f), new Vector2(0.8f, 0.5f), fill, 8);
                    L("Base", c, w, true, NeonDraw.RectPoints(new Vector2(0f, -0.1f), new Vector2(0.8f, 0.5f)));
                    L("Lid", c, w, false, new[] { new Vector3(-0.4f, 0.15f), new Vector3(-0.35f, 0.3f), new Vector3(-0.15f, 0.38f), new Vector3(0.15f, 0.38f), new Vector3(0.35f, 0.3f), new Vector3(0.4f, 0.15f) });
                    L("Lock", gold, w, true, NeonDraw.RectPoints(new Vector2(0f, 0.08f), new Vector2(0.12f, 0.14f)));
                    break;
                case 3:   // BARREL
                    NeonDraw.Fill(body, "Fill", Vector2.zero, new Vector2(0.6f, 0.8f), fill, 8);
                    L("Left", c, w, false, new[] { new Vector3(-0.28f, 0.4f), new Vector3(-0.36f, 0f), new Vector3(-0.28f, -0.4f) });
                    L("Right", c, w, false, new[] { new Vector3(0.28f, 0.4f), new Vector3(0.36f, 0f), new Vector3(0.28f, -0.4f) });
                    L("Top", c, w, false, new[] { new Vector3(-0.28f, 0.4f), new Vector3(0.28f, 0.4f) });
                    L("Bottom", c, w, false, new[] { new Vector3(-0.28f, -0.4f), new Vector3(0.28f, -0.4f) });
                    L("Band", gold, w * 0.7f, false, new[] { new Vector3(-0.34f, 0.18f), new Vector3(0.34f, 0.18f) });
                    L("Band2", gold, w * 0.7f, false, new[] { new Vector3(-0.34f, -0.18f), new Vector3(0.34f, -0.18f) });
                    break;
                case 4:   // CRYSTAL
                    L("Gem", c, w, true, new[] { new Vector3(0f, 0.45f), new Vector3(0.32f, 0.12f), new Vector3(0f, -0.45f), new Vector3(-0.32f, 0.12f) });
                    L("Facet", white, w * 0.6f, false, new[] { new Vector3(-0.32f, 0.12f), new Vector3(0.32f, 0.12f) });
                    L("Facet2", white, w * 0.6f, false, new[] { new Vector3(0f, 0.45f), new Vector3(0f, -0.45f) });
                    break;
                case 5:   // EGG with a zig-zag band
                {
                    var egg = NeonDraw.CirclePoints(Vector2.zero, 1f, 18);
                    for (int i = 0; i < egg.Length; i++) egg[i] = new Vector3(egg[i].x * 0.3f, egg[i].y * (egg[i].y > 0 ? 0.45f : 0.36f), 0f);
                    L("Egg", c, w, true, egg);
                    L("Zig", gold, w * 0.7f, false, new[] { new Vector3(-0.29f, 0.02f), new Vector3(-0.17f, 0.1f), new Vector3(-0.05f, 0.02f), new Vector3(0.07f, 0.1f), new Vector3(0.19f, 0.02f), new Vector3(0.29f, 0.08f) });
                    break;
                }
                case 6:   // RETRO TV with antennas
                    NeonDraw.Fill(body, "Fill", new Vector2(0f, -0.08f), new Vector2(0.8f, 0.58f), fill, 8);
                    L("Tv", c, w, true, NeonDraw.RectPoints(new Vector2(0f, -0.08f), new Vector2(0.8f, 0.58f)));
                    L("Screen", white, w * 0.6f, true, NeonDraw.RectPoints(new Vector2(-0.06f, -0.08f), new Vector2(0.5f, 0.42f)));
                    L("Antenna", c, w * 0.7f, false, new[] { new Vector3(-0.2f, 0.42f), new Vector3(0f, 0.21f), new Vector3(0.2f, 0.42f) });
                    L("Knob", c, w * 0.7f, true, NeonDraw.CirclePoints(new Vector2(0.3f, 0f), 0.04f, 8));
                    break;
                case 7:   // DICE
                    NeonDraw.Fill(body, "Fill", Vector2.zero, new Vector2(0.75f, 0.75f), fill, 8);
                    L("Die", c, w, true, NeonDraw.RectPoints(Vector2.zero, new Vector2(0.75f, 0.75f)));
                    float[] px = { -0.2f, 0.2f, 0f, -0.2f, 0.2f }, py = { 0.2f, 0.2f, 0f, -0.2f, -0.2f };
                    for (int i = 0; i < 5; i++) L("Pip", c, w * 0.8f, true, NeonDraw.CirclePoints(new Vector2(px[i], py[i]), 0.045f, 6));
                    break;
                case 8:   // PINATA star
                {
                    var star = new Vector3[10];
                    for (int i = 0; i < 10; i++)
                    {
                        float a = Mathf.PI * 0.5f + i * Mathf.PI / 5f, rr = i % 2 == 0 ? 0.45f : 0.2f;
                        star[i] = new Vector3(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr, 0f);
                    }
                    L("Star", c, w, true, star);
                    L("Tassel", gold, w * 0.6f, false, new[] { new Vector3(0f, -0.2f), new Vector3(0f, -0.45f) });
                    break;
                }
                case 9:   // UFO
                {
                    var saucer = NeonDraw.CirclePoints(Vector2.zero, 1f, 18);
                    for (int i = 0; i < saucer.Length; i++) saucer[i] = new Vector3(saucer[i].x * 0.45f, saucer[i].y * 0.12f - 0.05f, 0f);
                    L("Saucer", c, w, true, saucer);
                    L("Dome", white, w * 0.8f, false, new[] { new Vector3(-0.2f, 0.05f), new Vector3(-0.15f, 0.2f), new Vector3(0f, 0.27f), new Vector3(0.15f, 0.2f), new Vector3(0.2f, 0.05f) });
                    for (int i = -1; i <= 1; i++) L("Light", gold, w, true, NeonDraw.CirclePoints(new Vector2(i * 0.22f, -0.07f), 0.025f, 6));
                    break;
                }
                default:  // DEFAULT: a box with a question mark
                {
                    const float s = 0.8f;
                    NeonDraw.Fill(body, "Fill", Vector2.zero, new Vector2(s, s), fill, 8);
                    L("Outline", c, w, true, NeonDraw.RectPoints(Vector2.zero, new Vector2(s, s)));
                    var q = new[]
                    {
                        new Vector3(-0.15f, 0.13f), new Vector3(-0.12f, 0.21f), new Vector3(-0.04f, 0.25f), new Vector3(0.06f, 0.25f),
                        new Vector3(0.14f, 0.2f), new Vector3(0.16f, 0.11f), new Vector3(0.1f, 0.04f), new Vector3(0.02f, 0f),
                        new Vector3(0f, -0.05f), new Vector3(0f, -0.1f),
                    };
                    L("Q", c, w * 0.9f, false, q);
                    L("Dot", c, w * 1.1f, false, new[] { new Vector3(0f, -0.18f), new Vector3(0f, -0.21f) });
                    break;
                }
            }
        }
    }

    /// <summary>DARK MAGE box: bobs up and down, turns slowly on its vertical axis and pulses in size.</summary>
    public class Levitate : MonoBehaviour
    {
        float t;
        void Update()
        {
            t += Time.deltaTime;
            float pulse = 1f + Mathf.Sin(t * 3.1f) * 0.08f;
            transform.localPosition = new Vector3(0f, Mathf.Sin(t * 2f) * 0.12f, 0f);
            transform.localScale = new Vector3(Mathf.Cos(t * 1.6f) * pulse, pulse, 1f);
        }
    }

    /// <summary>DARK MAGE spikes: the little flames flicker (tips sway and stretch). Looks only - the hit box doesn't move.</summary>
    public class FlameFlicker : MonoBehaviour
    {
        LineRenderer lr;
        Vector3[] basePts, pts;
        float seed;

        void Start()
        {
            lr = GetComponent<LineRenderer>();
            basePts = new Vector3[lr.positionCount];
            lr.GetPositions(basePts);
            pts = (Vector3[])basePts.Clone();
            seed = transform.position.x * 1.7f;
        }

        void Update()
        {
            if (lr == null || !lr.isVisible) return;
            float t = Time.time * 9f + seed;
            for (int i = 1; i < basePts.Length; i++)
            {
                if (i % 4 == 0) continue;   // the bases stay on the ground
                var b = basePts[i];
                float k = i % 4 == 2 ? 1f : 0.4f;   // the tip moves most
                pts[i] = new Vector3(b.x + Mathf.Sin(t + i * 1.3f) * 0.06f * k, b.y * (1f + Mathf.Sin(t * 1.4f + i) * 0.12f * k), b.z);
            }
            lr.SetPositions(pts);
        }
    }
}
