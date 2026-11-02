using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// How the box effects look in each EFFECTS style: the thing you slip on (SOAP), what you're stuck in
    /// (FREEZE) and the teleport flash. Lightning lives in LightningFx, shields in OutfitShapes.
    /// </summary>
    public static class EffectSkins
    {
        // =====================================================================
        // SOAP: the object on the track (local space, its bottom on the ground at y = 0)
        // =====================================================================

        static readonly Color Brown = new Color(0.65f, 0.38f, 0.18f), Black = new Color(0.05f, 0.05f, 0.08f);

        /// <summary>
        /// What goes with a slip on a unique set's soap, on the slipping runner (also a ghost): the frog the DARK MAGE
        /// book turns it into, or the SPARTAN shield to surf on (the stickman moves them).
        /// Gone when the slip ends.
        /// </summary>
        /// <summary>The puff of smoke when a runner turns into the frog and back.</summary>
        public static void FrogPuff(Vector3 at)
        {
            Particles.Burst(at + Vector3.up * 0.2f, new Color(0.35f, 1f, 0.45f, 0.7f), 10, 1.5f, 0.6f, 0.5f, Particles.Tex.Smoke, -0.1f);
            Particles.Burst(at + Vector3.up * 0.3f, Cosmetics.DarkLight, 14, 4f, 0.14f, 0.4f, Particles.Tex.Spark);
        }

        public static Transform SlipProp(Transform runner, StunKind kind, int order)
        {
            var go = new GameObject(kind == StunKind.Cursed ? "Frog" : "Sled");
            go.transform.SetParent(runner, false);
            if (kind == StunKind.Cursed)
            {
                // a neon frog sitting on the ground, facing the way the runner ran
                FrogPuff(runner.position);
                Color g = new Color(0.35f, 1f, 0.45f), dark = new Color(0.15f, 0.5f, 0.2f);
                System.Action<string, Color, float, bool, Vector3[]> L = (n, col, w, loop, pts) => NeonDraw.Line(go.transform, n, NeonDraw.Hdr(col, 2.2f), w, loop, pts, order + 1);
                var body = NeonDraw.CirclePoints(Vector2.zero, 1f, 18);
                for (int i = 0; i < body.Length; i++) body[i] = new Vector3(body[i].x * 0.32f, 0.2f + body[i].y * 0.18f, 0f);
                NeonDraw.Fill(go.transform, "Fill", new Vector2(0f, 0.2f), new Vector2(0.55f, 0.3f), new Color(dark.r, dark.g, dark.b, 0.6f), order);
                L("Body", g, 0.06f, true, body);
                L("Eye", g, 0.05f, true, NeonDraw.CirclePoints(new Vector2(0.2f, 0.42f), 0.08f, 10));
                L("Pupil", Color.white, 0.04f, true, NeonDraw.CirclePoints(new Vector2(0.22f, 0.43f), 0.025f, 6));
                L("BackLeg", g, 0.05f, false, new[] { new Vector3(-0.2f, 0.12f), new Vector3(-0.36f, 0.25f), new Vector3(-0.42f, 0.02f), new Vector3(-0.22f, 0.01f) });
                L("FrontLeg", g, 0.05f, false, new[] { new Vector3(0.18f, 0.08f), new Vector3(0.24f, 0.01f), new Vector3(0.34f, 0.01f) });
                L("Mouth", dark, 0.03f, false, new[] { new Vector3(0.22f, 0.24f), new Vector3(0.31f, 0.22f) });
                Particles.Motes(go.transform, new Vector3(0f, 0.3f, 0f), 10f, 0.3f, Cosmetics.DarkLight, order + 2);   // the curse still glows on it
            }
            else
            {
                var body = new GameObject("Shield").transform;
                body.SetParent(go.transform, false);
                body.localScale = new Vector3(1.5f, 1.5f, 1f);
                DrawSoap(body, Cosmetics.Spartan(CosmeticSlot.Soap), null);
                // sparks spraying back from under it as it scrapes along
                var sparks = Particles.Create(go.transform, new Vector3(-0.45f, 0.05f, 0f), Particles.Tex.Spark, order + 2, true);
                var main = sparks.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.13f);
                main.startColor = new ParticleSystem.MinMaxGradient(Cosmetics.HotGold, new Color(1f, 0.55f, 0.2f));
                main.gravityModifier = 1.2f;
                var em = sparks.emission;
                em.rateOverTime = 60f * Particles.Density;
                var vel = sparks.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.World;
                vel.x = new ParticleSystem.MinMaxCurve(-4f, -1.5f);
                vel.y = new ParticleSystem.MinMaxCurve(0.5f, 2f);
                vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                sparks.Play();
                go.SetActive(false);   // shown once the runner is on it
            }
            return go.transform;
        }

        /// <summary>Draws the slippery object of a SOAP style. `tint` (the thrower's own, shown green) replaces every colour.</summary>
        public static void DrawSoap(Transform body, int style, Color? tint)
        {
            Color main = tint ?? Cosmetics.ColorOf(CosmeticSlot.Soap, style);
            System.Func<Color, Color> C = col => tint ?? col;
            System.Action<string, Color, float, bool, Vector3[]> L = (n, col, w, loop, pts) => NeonDraw.Line(body, n, NeonDraw.Hdr(col, 2.2f), w, loop, pts, 13);
            System.Action<Vector2, Vector2, Color> F = (c, s, col) => NeonDraw.Fill(body, "Fill", c, s, new Color(col.r, col.g, col.b, 0.5f), 12);
            if (Cosmetics.IsSpartan(CosmeticSlot.Soap, style))
            {
                // a dropped shield lying on its back, slowly rocking
                var rock = new GameObject("Rock").transform;
                rock.SetParent(body, false);
                rock.gameObject.AddComponent<Rocker>();
                Color red = tint ?? Cosmetics.SpartaRed, gold = tint ?? Cosmetics.SpartaGold;
                var disc = NeonDraw.CirclePoints(Vector2.zero, 1f, 16);
                var rim = NeonDraw.CirclePoints(Vector2.zero, 1f, 18);
                for (int i = 0; i < disc.Length; i++) disc[i] = new Vector3(disc[i].x * 0.18f, 0.09f + disc[i].y * 0.04f, 0f);
                for (int i = 0; i < rim.Length; i++) rim[i] = new Vector3(rim[i].x * 0.36f, 0.09f + rim[i].y * 0.08f, 0f);
                NeonDraw.Line(rock, "Disc", NeonDraw.Hdr(red, 1.8f), 0.12f, true, disc, 12);
                NeonDraw.Line(rock, "Rim", NeonDraw.Hdr(gold, 2.4f), 0.05f, true, rim, 13);
                return;
            }
            if (Cosmetics.IsDarkMage(CosmeticSlot.Soap, style))
            {
                // an open spell book, its pages flipping fast
                Color db = tint ?? Cosmetics.DarkBlue, dl = tint ?? Cosmetics.DarkLight;
                NeonDraw.Fill(body, "Fill", new Vector2(0f, 0.08f), new Vector2(0.7f, 0.12f), new Color(db.r, db.g, db.b, 0.7f), 12);
                L("Left", dl, 0.045f, true, new[] { new Vector3(0f, 0.04f), new Vector3(-0.36f, 0.08f), new Vector3(-0.36f, 0.2f), new Vector3(0f, 0.16f) });
                L("Right", dl, 0.045f, true, new[] { new Vector3(0f, 0.04f), new Vector3(0.36f, 0.08f), new Vector3(0.36f, 0.2f), new Vector3(0f, 0.16f) });
                var page = NeonDraw.Line(body, "Page", NeonDraw.Hdr(dl, 2.4f), 0.035f, false, new[] { new Vector3(0f, 0.16f), new Vector3(0.34f, 0.2f) }, 14);
                body.gameObject.AddComponent<PageFlip>().page = page.transform;
                Particles.Motes(body, new Vector3(0f, 0.2f, 0f), 12f, 0.25f, dl, 14);   // magic dust off the pages
                return;
            }
            switch (style)
            {
                case 1:   // YELLOW BANANA peel
                    L("Peel", main, 0.05f, true, new[] { new Vector3(-0.32f, 0.04f), new Vector3(-0.15f, 0.14f), new Vector3(0.15f, 0.14f), new Vector3(0.32f, 0.04f), new Vector3(0.12f, 0.08f), new Vector3(-0.12f, 0.08f) });
                    L("Flap", main, 0.045f, false, new[] { new Vector3(-0.04f, 0.13f), new Vector3(-0.22f, 0.32f) });
                    L("Flap2", main, 0.045f, false, new[] { new Vector3(0.04f, 0.13f), new Vector3(0.2f, 0.34f) });
                    L("Tip", C(Brown), 0.05f, false, new[] { new Vector3(0.3f, 0.04f), new Vector3(0.37f, 0.02f) });
                    break;
                case 2:   // BROWN POOP: three swirls and a tip
                    F(new Vector2(0f, 0.08f), new Vector2(0.5f, 0.14f), main);
                    L("Swirl1", main, 0.05f, true, NeonDraw.CirclePoints(Vector2.zero, 1f, 12).Scale(0.25f, 0.07f, 0f, 0.08f));
                    L("Swirl2", main, 0.05f, true, NeonDraw.CirclePoints(Vector2.zero, 1f, 12).Scale(0.18f, 0.06f, 0f, 0.2f));
                    L("Swirl3", main, 0.05f, true, NeonDraw.CirclePoints(Vector2.zero, 1f, 12).Scale(0.1f, 0.05f, 0f, 0.3f));
                    L("Tip", main, 0.05f, false, new[] { new Vector3(0f, 0.35f), new Vector3(0.05f, 0.42f) });
                    break;
                case 3:   // OIL PUDDLE: black with a rainbow sheen
                    NeonDraw.Fill(body, "Fill", new Vector2(0f, 0.03f), new Vector2(0.85f, 0.08f), tint.HasValue ? new Color(main.r, main.g, main.b, 0.4f) : new Color(0.05f, 0.05f, 0.1f, 0.85f), 12);
                    L("Sheen", main, 0.04f, true, NeonDraw.CirclePoints(Vector2.zero, 1f, 16).Scale(0.43f, 0.06f, 0f, 0.04f));
                    L("Sheen2", C(new Color(0.3f, 0.9f, 1f)), 0.03f, false, new[] { new Vector3(-0.2f, 0.05f), new Vector3(0.1f, 0.06f) });
                    break;
                case 4:   // ICE CUBE
                    F(new Vector2(0f, 0.16f), new Vector2(0.3f, 0.3f), main);
                    L("Edge", main, 0.045f, true, NeonDraw.RectPoints(new Vector2(0f, 0.16f), new Vector2(0.3f, 0.3f)));
                    L("Frost", C(Color.white), 0.025f, false, new[] { new Vector3(-0.08f, 0.24f), new Vector3(0.02f, 0.14f) });
                    break;
                case 5:   // MARBLES scattered about
                {
                    Color[] mc = { new Color(0.3f, 0.9f, 1f), new Color(1f, 0.4f, 0.75f), new Color(1f, 0.85f, 0.25f), new Color(0.35f, 1f, 0.45f), new Color(0.7f, 0.4f, 1f) };
                    float[] xs = { -0.3f, -0.12f, 0.05f, 0.2f, 0.34f };
                    for (int i = 0; i < 5; i++) L("Marble", C(mc[i]), 0.035f, true, NeonDraw.CirclePoints(new Vector2(xs[i], 0.06f + (i % 2) * 0.03f), 0.055f, 8));
                    break;
                }
                case 6:   // SKATEBOARD
                    L("Deck", main, 0.05f, false, new[] { new Vector3(-0.42f, 0.2f), new Vector3(-0.33f, 0.12f), new Vector3(0.33f, 0.12f), new Vector3(0.42f, 0.2f) });
                    L("Wheel", C(Color.white), 0.035f, true, NeonDraw.CirclePoints(new Vector2(-0.22f, 0.05f), 0.05f, 8));
                    L("Wheel2", C(Color.white), 0.035f, true, NeonDraw.CirclePoints(new Vector2(0.22f, 0.05f), 0.05f, 8));
                    break;
                case 7:   // GREEN SLIME: a blob with drips
                    F(new Vector2(0f, 0.05f), new Vector2(0.7f, 0.1f), main);
                    L("Blob", main, 0.045f, true, new[] { new Vector3(-0.38f, 0.01f), new Vector3(-0.3f, 0.1f), new Vector3(-0.1f, 0.14f), new Vector3(0.05f, 0.2f), new Vector3(0.2f, 0.12f), new Vector3(0.38f, 0.08f), new Vector3(0.4f, 0.01f) });
                    L("Drop", main, 0.04f, true, NeonDraw.CirclePoints(new Vector2(0.1f, 0.32f), 0.04f, 8));
                    break;
                case 8:   // RUBBER DUCK
                    L("Body", main, 0.05f, true, NeonDraw.CirclePoints(Vector2.zero, 1f, 14).Scale(0.22f, 0.12f, 0f, 0.13f));
                    L("Head", main, 0.05f, true, NeonDraw.CirclePoints(new Vector2(0.12f, 0.33f), 0.09f, 10));
                    L("Beak", C(new Color(1f, 0.55f, 0.15f)), 0.04f, true, new[] { new Vector3(0.2f, 0.34f), new Vector3(0.32f, 0.31f), new Vector3(0.2f, 0.29f) });
                    break;
                case 9:   // ROLLER SKATE
                    L("Boot", main, 0.05f, true, new[] { new Vector3(-0.2f, 0.1f), new Vector3(0.25f, 0.1f), new Vector3(0.25f, 0.18f), new Vector3(0.0f, 0.22f), new Vector3(0.0f, 0.42f), new Vector3(-0.2f, 0.42f) });
                    L("Wheel", C(new Color(1f, 0.85f, 0.25f)), 0.035f, true, NeonDraw.CirclePoints(new Vector2(-0.12f, 0.04f), 0.05f, 8));
                    L("Wheel2", C(new Color(1f, 0.85f, 0.25f)), 0.035f, true, NeonDraw.CirclePoints(new Vector2(0.17f, 0.04f), 0.05f, 8));
                    break;
                default:  // PINK SOAP: a bar with bubbles
                    F(new Vector2(0f, 0.12f), new Vector2(0.62f, 0.22f), main);
                    L("Edge", main, 0.05f, true, NeonDraw.RectPoints(new Vector2(0f, 0.12f), new Vector2(0.62f, 0.22f)));
                    L("Shine", C(Color.white), 0.03f, false, new[] { new Vector3(-0.2f, 0.17f), new Vector3(0.05f, 0.17f) });
                    L("Bubble", main, 0.025f, true, NeonDraw.CirclePoints(new Vector2(0.12f, 0.32f), 0.06f, 10));
                    L("Bubble2", main, 0.02f, true, NeonDraw.CirclePoints(new Vector2(-0.08f, 0.4f), 0.04f, 8));
                    break;
            }
        }

        /// <summary>Squash a unit shape into an ellipse at a centre.</summary>
        static Vector3[] Scale(this Vector3[] pts, float sx, float sy, float cx, float cy)
        {
            for (int i = 0; i < pts.Length; i++) pts[i] = new Vector3(cx + pts[i].x * sx, cy + pts[i].y * sy, 0f);
            return pts;
        }

        // =====================================================================
        // FREEZE: what you're stuck in (around a stickman: feet at y = -0.94)
        // =====================================================================

        /// <summary>How the stickman stands while stuck (0 = as it was).</summary>
        public static StickmanVisual.FrozenPose PoseFor(int style)
        {
            switch (style)
            {
                case 10: return StickmanVisual.FrozenPose.Lotus;     // DARK MAGE: levitating
                case 11: return StickmanVisual.FrozenPose.Crouch;    // SPARTAN: behind the raised shield
                case 1: return StickmanVisual.FrozenPose.Typing;     // HOT DESK
                case 7: return StickmanVisual.FrozenPose.Sleeping;   // SLEEPING
                case 8: return StickmanVisual.FrozenPose.Hero;       // STATUE
                case 9: return StickmanVisual.FrozenPose.Phone;      // PHONE BOOTH
                default: return StickmanVisual.FrozenPose.None;
            }
        }

        /// <summary>Builds what a FREEZE style traps you in. `alpha` = see-through ghosts; `fillOrder` / `lineOrder` = sorting.</summary>
        public static FreezeProp MakeFreeze(Transform parent, int style, float alpha, int fillOrder, int lineOrder)
        {
            var go = new GameObject("Ice");
            go.transform.SetParent(parent, false);
            var prop = go.AddComponent<FreezeProp>();
            prop.style = style;
            var t = go.transform;
            Color c = Cosmetics.ColorOf(CosmeticSlot.Freeze, style);
            prop.color = c;
            System.Action<string, Color, float, bool, Vector3[]> L = (n, col, w, loop, pts) => NeonDraw.Line(t, n, NeonDraw.Hdr(col, 2f, alpha), w, loop, pts, lineOrder);
            System.Func<Vector2, Vector2, Color, float, SpriteRenderer> F = (cen, size, col, a) => NeonDraw.Fill(t, "Fill", cen, size, new Color(col.r, col.g, col.b, a * alpha), fillOrder);
            if (Cosmetics.IsSpartan(CosmeticSlot.Freeze, style))
            {
                // crouched behind a raised aspis while arrows rain down and stick in it and the ground
                Vector2 sc = new Vector2(0.3f, 0.25f);
                L("Disc", Cosmetics.SpartaRed, 0.5f, true, NeonDraw.CirclePoints(sc, 0.25f, 16));
                L("Rim", Cosmetics.SpartaGold, 0.08f, true, NeonDraw.CirclePoints(sc, 0.5f, 20));
                L("Lambda", Cosmetics.SpartaGold, 0.07f, false, new[] { new Vector3(sc.x - 0.22f, sc.y - 0.2f), new Vector3(sc.x, sc.y + 0.25f), new Vector3(sc.x + 0.22f, sc.y - 0.2f) });
                prop.color = Cosmetics.SpartaGold;
                prop.arrows = true;
                prop.lineOrder = lineOrder;
                prop.alpha = alpha;
                return prop;
            }
            if (Cosmetics.IsDarkMage(CosmeticSlot.Freeze, style))
            {
                // levitating over a glowing rune circle
                var ring = NeonDraw.CirclePoints(Vector2.zero, 1f, 24);
                for (int i = 0; i < ring.Length; i++) ring[i] = new Vector3(ring[i].x * 0.75f, -0.95f + ring[i].y * 0.12f, 0f);
                L("Rune", Cosmetics.DarkLight, 0.05f, true, ring);
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.PI * 0.5f + 0.4f;
                    var at = new Vector3(Mathf.Cos(a) * 0.75f, -0.95f + Mathf.Sin(a) * 0.12f, 0f);
                    L("Spark", Cosmetics.DarkLight, 0.04f, false, new[] { at, at + new Vector3(0f, 0.22f, 0f) });
                }
                prop.color = Cosmetics.DarkLight;
                prop.pulse = true;
                prop.spells = true;   // spell letters spin up into the sky
                var motes = Particles.Motes(t, new Vector3(0f, -0.95f, 0f), 30f, 0.75f, Cosmetics.DarkLight, lineOrder + 1);
                var mm = motes.main;
                mm.gravityModifier = -0.25f;   // drifting up with you
                prop.lineOrder = lineOrder;
                prop.alpha = alpha;
                return prop;
            }
            switch (style)
            {
                case 1:   // HOT DESK: desk, chair and a computer with a flickering screen
                    L("Desk", c, 0.06f, false, new[] { new Vector3(0.95f, -0.94f), new Vector3(0.95f, -0.3f), new Vector3(0.15f, -0.3f), new Vector3(0.15f, -0.94f) });
                    L("Screen", c, 0.06f, true, NeonDraw.RectPoints(new Vector2(0.62f, 0.05f), new Vector2(0.5f, 0.36f)));
                    L("Stand", c, 0.05f, false, new[] { new Vector3(0.62f, -0.13f), new Vector3(0.62f, -0.3f) });
                    L("Chair", c, 0.05f, false, new[] { new Vector3(-0.32f, 0.05f), new Vector3(-0.28f, -0.47f), new Vector3(0.12f, -0.47f) });
                    L("ChairLeg", c, 0.05f, false, new[] { new Vector3(-0.1f, -0.47f), new Vector3(-0.1f, -0.94f) });
                    prop.flicker = F(new Vector2(0.62f, 0.05f), new Vector2(0.46f, 0.32f), c, 0.5f);
                    break;
                case 2:   // CARDBOARD BOX, flaps open on top
                    F(new Vector2(0f, -0.15f), new Vector2(1.3f, 1.6f), c, 0.9f);
                    L("Edge", c, 0.07f, true, NeonDraw.RectPoints(new Vector2(0f, -0.15f), new Vector2(1.3f, 1.6f)));
                    L("Tape", new Color(1f, 0.9f, 0.6f), 0.04f, false, new[] { new Vector3(0f, 0.65f), new Vector3(0f, -0.95f) });
                    L("Flap", c, 0.06f, false, new[] { new Vector3(-0.65f, 0.65f), new Vector3(-0.95f, 0.95f) });
                    L("Flap2", c, 0.06f, false, new[] { new Vector3(0.65f, 0.65f), new Vector3(0.95f, 0.95f) });
                    break;
                case 3:   // COFFIN
                {
                    var shape = new[] { new Vector3(0f, 1.1f), new Vector3(0.5f, 0.8f), new Vector3(0.4f, -0.98f), new Vector3(-0.4f, -0.98f), new Vector3(-0.5f, 0.8f) };
                    F(new Vector2(0f, 0f), new Vector2(0.85f, 1.9f), c, 0.85f);
                    L("Edge", c, 0.07f, true, shape);
                    L("Cross", new Color(1f, 0.85f, 0.4f), 0.05f, false, new[] { new Vector3(0f, 0.65f), new Vector3(0f, 0.05f) });
                    L("Cross2", new Color(1f, 0.85f, 0.4f), 0.05f, false, new[] { new Vector3(-0.2f, 0.45f), new Vector3(0.2f, 0.45f) });
                    break;
                }
                case 4:   // CAGE with bars
                    L("Frame", c, 0.07f, true, NeonDraw.RectPoints(new Vector2(0f, 0.05f), new Vector2(1.4f, 2.1f)));
                    for (int i = 1; i < 5; i++) L("Bar", c, 0.04f, false, new[] { new Vector3(-0.7f + i * 0.28f, 1.1f), new Vector3(-0.7f + i * 0.28f, -1f) });
                    L("Hook", c, 0.05f, false, new[] { new Vector3(0f, 1.1f), new Vector3(0f, 1.35f) });
                    break;
                case 5:   // JELLY: a wobbling green block
                    F(new Vector2(0f, 0.05f), new Vector2(1.5f, 2.2f), c, 0.4f);
                    L("Edge", c, 0.07f, true, NeonDraw.RectPoints(new Vector2(0f, 0.05f), new Vector2(1.5f, 2.2f)));
                    L("Shine", Color.white, 0.04f, false, new[] { new Vector3(-0.5f, 0.9f), new Vector3(-0.2f, 0.9f) });
                    prop.wobble = true;
                    break;
                case 6:   // BUBBLE: floats a little
                    F(new Vector2(0f, 0.05f), new Vector2(1.6f, 1.6f), c, 0.12f);
                    L("Edge", c, 0.06f, true, NeonDraw.CirclePoints(new Vector2(0f, 0.05f), 1.2f, 28));
                    L("Shine", Color.white, 0.05f, false, new[] { new Vector3(-0.75f, 0.55f), new Vector3(-0.55f, 0.85f), new Vector3(-0.25f, 1.05f) });
                    prop.bob = true;
                    break;
                case 7:   // SLEEPING: a "Z Z Z" floating up
                    for (int i = 0; i < 3; i++)
                    {
                        float s = 0.12f + i * 0.05f;
                        var z = new GameObject("Z").transform;
                        z.SetParent(t, false);
                        NeonDraw.Line(z, "Z", NeonDraw.Hdr(c, 2f, alpha), 0.04f, false, new[] { new Vector3(-s, s), new Vector3(s, s), new Vector3(-s, -s), new Vector3(s, -s) }, lineOrder);
                        prop.zs[i] = z;
                    }
                    break;
                case 8:   // STATUE on a golden plinth
                    F(new Vector2(0f, -1.1f), new Vector2(1.2f, 0.32f), c, 0.6f);
                    L("Plinth", c, 0.07f, true, NeonDraw.RectPoints(new Vector2(0f, -1.1f), new Vector2(1.2f, 0.32f)));
                    L("Glint", Color.white, 0.04f, false, new[] { new Vector3(0.45f, 0.75f), new Vector3(0.55f, 0.85f) });
                    L("Glint2", Color.white, 0.04f, false, new[] { new Vector3(-0.5f, 0.2f), new Vector3(-0.42f, 0.3f) });
                    break;
                case 9:   // PHONE BOOTH
                    F(new Vector2(0f, 0.1f), new Vector2(1.3f, 2.3f), c, 0.15f);
                    L("Booth", c, 0.07f, true, NeonDraw.RectPoints(new Vector2(0f, 0.1f), new Vector2(1.3f, 2.3f)));
                    L("Sign", c, 0.1f, false, new[] { new Vector3(-0.45f, 1.1f), new Vector3(0.45f, 1.1f) });
                    L("Pane", c, 0.03f, false, new[] { new Vector3(-0.65f, 0.4f), new Vector3(0.65f, 0.4f) });
                    L("Pane2", c, 0.03f, false, new[] { new Vector3(-0.65f, -0.3f), new Vector3(0.65f, -0.3f) });
                    break;
                default:  // ICE BLOCK with frost lines
                    F(new Vector2(0f, 0.05f), new Vector2(1.5f, 2.2f), c, 0.28f);
                    L("Edge", c, 0.07f, true, NeonDraw.RectPoints(new Vector2(0f, 0.05f), new Vector2(1.5f, 2.2f)));
                    L("Frost", c, 0.03f, false, new[] { new Vector3(-0.55f, 0.9f), new Vector3(-0.2f, 0.3f), new Vector3(-0.45f, -0.4f) });
                    L("Frost2", c, 0.03f, false, new[] { new Vector3(0.5f, 0.7f), new Vector3(0.25f, 0.0f), new Vector3(0.5f, -0.8f) });
                    break;
            }
            return prop;
        }
    }

    /// <summary>
    /// Something a frozen runner is stuck in (FreezeProp from EffectSkins.MakeFreeze): animates it (screen
    /// flicker, jelly wobble, floating Zs) and cracks / shakes in the last second.
    /// </summary>
    public class FreezeProp : MonoBehaviour
    {
        public int style;
        public Color color;
        public SpriteRenderer flicker;
        public bool wobble, bob, pulse, spells, arrows;

        // SPARTAN: arrows falling diagonally; they stop where they hit (the shield or the ground) and stick
        readonly System.Collections.Generic.List<Transform> arrowList = new System.Collections.Generic.List<Transform>();
        readonly System.Collections.Generic.List<float> arrowStop = new System.Collections.Generic.List<float>();
        float nextArrow;
        static readonly Vector3 ArrowDir = new Vector3(0.45f, -1f, 0f);

        void UpdateArrows()
        {
            if (age >= nextArrow && age < 3f)
            {
                nextArrow = age + 0.09f;
                var t = new GameObject("Arrow").transform;
                t.SetParent(transform, false);
                float x = Random.Range(-1.6f, 1.4f);
                t.localPosition = new Vector3(x - 2.2f, 4.5f, 0f);
                // where it stops: on the shield (over it) or in the ground
                bool onShield = x > -0.4f && x < 0.9f;
                arrowList.Add(t);
                arrowStop.Add(onShield ? 0.55f : -0.9f);
                var d = ArrowDir.normalized;
                NeonDraw.Line(t, "Shaft", NeonDraw.Hdr(Cosmetics.SpartaGold, 2f, alpha), 0.03f, false, new[] { -d * 0.45f, Vector3.zero }, lineOrder + 1);
                NeonDraw.Line(t, "Fletch", NeonDraw.Hdr(Cosmetics.SpartaRed, 2f, alpha), 0.05f, false, new[] { -d * 0.45f, -d * 0.35f }, lineOrder + 1);
            }
            for (int i = 0; i < arrowList.Count; i++)
            {
                var t = arrowList[i];
                if (t == null || t.localPosition.y <= arrowStop[i]) continue;
                t.localPosition += ArrowDir.normalized * Time.deltaTime * 14f;
                if (t.localPosition.y <= arrowStop[i]) Particles.Burst(t.position, Cosmetics.HotGold, 3, 2f, 0.1f, 0.25f, Particles.Tex.Spark);   // thunk
            }
        }
        public int lineOrder;
        public float alpha = 1f;

        // DARK MAGE: rune letters rising and spinning while you float
        static readonly Vector3[][] Runes =
        {
            new[] { new Vector3(-1, -1), new Vector3(0, 1), new Vector3(1, -1), new Vector3(-0.6f, 0.2f), new Vector3(0.6f, 0.2f) },
            new[] { new Vector3(-1, 1), new Vector3(0, -1), new Vector3(1, 1) },
            new[] { new Vector3(-1, 1), new Vector3(1, 1), new Vector3(-1, -1), new Vector3(1, -1) },
            new[] { new Vector3(-1, -1), new Vector3(-1, 1), new Vector3(0, 0), new Vector3(1, 1), new Vector3(1, -1) },
            new[] { new Vector3(0, -1), new Vector3(0, 1), new Vector3(1, 0.4f), new Vector3(0, -0.2f) },
            new[] { new Vector3(-1, 1), new Vector3(1, -1), new Vector3(0, 0), new Vector3(-1, -1), new Vector3(1, 1) },
            new[] { new Vector3(-1, 1), new Vector3(1, 1), new Vector3(0, 1), new Vector3(0, -1) },
            new[] { new Vector3(-1, -1), new Vector3(-1, 1), new Vector3(1, 0), new Vector3(-1, 0) },
            new[] { new Vector3(-1, 0), new Vector3(0, 1), new Vector3(1, 0), new Vector3(0, -1), new Vector3(-1, 0) },
            new[] { new Vector3(0, 1), new Vector3(0, -1), new Vector3(-1, 0.5f), new Vector3(0, 0), new Vector3(1, 0.5f) },
        };
        readonly System.Collections.Generic.List<Transform> letters = new System.Collections.Generic.List<Transform>();
        readonly System.Collections.Generic.List<float> letterAge = new System.Collections.Generic.List<float>();
        float nextLetter;
        const float LetterLife = 1.8f;

        void UpdateSpells()
        {
            if (age >= nextLetter)
            {
                nextLetter = age + 0.16f;
                var t = new GameObject("Spell").transform;
                t.SetParent(transform, false);
                t.localPosition = new Vector3(Random.Range(-0.7f, 0.7f), 0.4f, 0f);
                var glyph = Runes[Random.Range(0, Runes.Length)];
                var pts = new Vector3[glyph.Length];
                for (int i = 0; i < pts.Length; i++) pts[i] = glyph[i] * 0.12f;
                NeonDraw.Line(t, "Rune", NeonDraw.Hdr(Random.value < 0.5f ? Cosmetics.DarkLight : new Color(0.6f, 0.5f, 1f), 2.4f, alpha), 0.035f, false, pts, lineOrder + 1);
                letters.Add(t);
                letterAge.Add(0f);
            }
            for (int i = letters.Count - 1; i >= 0; i--)
            {
                letterAge[i] += Time.deltaTime;
                var t = letters[i];
                if (letterAge[i] >= LetterLife || t == null) { if (t != null) Destroy(t.gameObject); letters.RemoveAt(i); letterAge.RemoveAt(i); continue; }
                float k = letterAge[i] / LetterLife;
                t.localPosition += new Vector3(Mathf.Sin((letterAge[i] + i) * 4f) * 0.01f, Time.deltaTime * 2.2f, 0f);   // up into the sky, swaying
                t.localRotation = Quaternion.Euler(0f, 0f, letterAge[i] * 260f * (i % 2 == 0 ? 1f : -1f));
                t.localScale = Vector3.one * (1f + k * 0.8f) * (1f - k * k);
            }
        }
        public readonly Transform[] zs = new Transform[3];
        bool cracked;
        float age;

        /// <summary>The last second: the ice cracks, everything else starts to shake.</summary>
        public void Crack(float alpha, int lineOrder)
        {
            if (cracked) return;
            cracked = true;
            if (style == 0)
                NeonDraw.Line(transform, "Crack", NeonDraw.Hdr(Color.white, 2.2f, 0.9f * alpha), 0.035f, false,
                    new[] { new Vector3(-0.6f, 0.75f), new Vector3(-0.1f, 0.25f), new Vector3(-0.3f, -0.2f), new Vector3(0.25f, -0.6f), new Vector3(0.1f, -1f) }, lineOrder);
        }

        /// <summary>The ice bursts into shards; the other styles pop in a flash of their colour.</summary>
        public void Burst(LevelGenerator level)
        {
            if (style == 0) IceShards.Spawn(transform.position, level);
            else Explosion.Spawn(transform.position, color, 2f, 0.4f);
        }

        void Update()
        {
            age += Time.deltaTime;
            Vector3 shake = cracked && style != 0 ? (Vector3)(Random.insideUnitCircle * 0.05f) : Vector3.zero;
            transform.localPosition = shake + (bob ? new Vector3(0f, 0.15f + Mathf.Sin(age * 3f) * 0.08f, 0f) : Vector3.zero);
            if (wobble) transform.localScale = new Vector3(1f + Mathf.Sin(age * 9f) * 0.05f, 1f - Mathf.Sin(age * 9f) * 0.05f, 1f);
            if (pulse) transform.localScale = new Vector3(1f + Mathf.Sin(age * 4f) * 0.06f, 1f, 1f);
            if (spells) UpdateSpells();
            if (arrows) UpdateArrows();
            if (flicker != null)
            {
                var c = flicker.color;
                c.a = 0.25f + 0.3f * Mathf.PerlinNoise(age * 8f, 0f);
                flicker.color = c;
            }
            for (int i = 0; i < zs.Length; i++)
            {
                if (zs[i] == null) continue;
                float k = Mathf.Repeat(age * 0.5f + i / 3f, 1f);
                zs[i].localPosition = new Vector3(0.35f + k * 0.5f, 0.1f + k * 1.1f, 0f);
                zs[i].localScale = Vector3.one * (0.6f + k * 0.6f);
            }
        }
    }

    /// <summary>The TELEPORT flash in a style: something where you vanish, something where you appear.</summary>
    public class TeleportFx : MonoBehaviour
    {
        const float Life = 0.6f;
        int style;
        bool dark;   // DARK MAGE galaxy
        Vector3 from, to;
        float age;
        LineRenderer[] lines;
        Transform a, b;

        public static void Play(Vector3 from, Vector3 to, int style)
        {
            Color c = Cosmetics.ColorOf(CosmeticSlot.Teleport, style);
            if (Cosmetics.IsDarkMage(CosmeticSlot.Teleport, style)) AudioManager.Play(Sfx.DmTeleport, 0.8f);
            if (Cosmetics.IsSpartan(CosmeticSlot.Teleport, style))
            {
                // vanish in a gold streak upwards; a gold spear drops where you appear
                var streak = new GameObject("Streak");
                var lr = NeonDraw.Line(streak.transform, "Streak", NeonDraw.Hdr(Cosmetics.SpartaGold, 3f), 0.5f, false, new[] { from + new Vector3(0f, -0.8f), from + new Vector3(0f, 12f) }, 30);
                lr.useWorldSpace = true;
                Destroy(streak, 0.25f);
                Particles.Burst(from, Cosmetics.HotGold, 16, 4f, 0.2f, 0.5f, Particles.Tex.Spark, -0.5f);
                FallingSpear.Drop(to + new Vector3(0.3f, -0.95f, 0f), 0.5f);
                AudioManager.Play(Sfx.SpTeleport, 0.8f);
                return;
            }
            if (style == 0)
            {
                Explosion.Spawn(from, c, 1.6f, 0.4f);
                Explosion.Spawn(to, c, 1.6f, 0.4f);
                return;
            }
            var go = new GameObject("Teleport");
            var fx = go.AddComponent<TeleportFx>();
            fx.style = style; fx.from = from; fx.to = to;
            fx.Build(c);
        }

        void Build(Color c)
        {
            a = new GameObject("From").transform; a.SetParent(transform, false); a.position = from;
            b = new GameObject("To").transform; b.SetParent(transform, false); b.position = to;
            if (Cosmetics.IsDarkMage(CosmeticSlot.Teleport, style))
            {
                // MILKY WAY: a galaxy swirl - three arms of stars round a bright core
                foreach (var t in new[] { a, b })
                {
                    for (int arm = 0; arm < 3; arm++)
                    {
                        var pts = new Vector3[16];
                        for (int i = 0; i < pts.Length; i++)
                        {
                            float k = i / 15f, ang = arm * Mathf.PI * 2f / 3f + k * Mathf.PI * 1.6f;
                            pts[i] = new Vector3(Mathf.Cos(ang) * k * 1.3f, Mathf.Sin(ang) * k * 0.7f, 0f);
                        }
                        NeonDraw.Line(t, "Arm", NeonDraw.Hdr(arm == 0 ? Cosmetics.DarkLight : new Color(0.55f, 0.45f, 1f), 2.4f), 0.07f, false, pts, 25);
                    }
                    NeonDraw.Line(t, "Core", NeonDraw.Hdr(Color.white, 3f), 0.12f, true, NeonDraw.CirclePoints(Vector2.zero, 0.12f, 10), 26);
                    for (int i = 0; i < 8; i++)
                    {
                        Vector2 o = Random.insideUnitCircle * 1.3f;
                        o.y *= 0.6f;
                        NeonDraw.Line(t, "Star", NeonDraw.Hdr(Color.white, 2.4f), 0.05f, false, new[] { new Vector3(o.x, o.y), new Vector3(o.x + 0.03f, o.y + 0.03f) }, 26);
                    }
                }
                foreach (var t in new[] { a, b })
                {
                    // stars swirling round the core
                    var stars = Particles.Motes(t, Vector3.zero, 70f, 1.2f, new Color(0.7f, 0.85f, 1f), 27);
                    stars.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    var sm = stars.main;
                    sm.simulationSpace = ParticleSystemSimulationSpace.Local;
                    sm.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.6f);
                    var sr = stars.GetComponent<ParticleSystemRenderer>();
                    sr.sharedMaterial = Particles.Mat(Particles.Tex.Star);
                    Particles.Orbit(stars, t == a ? 6f : -6f, t == a ? -1.5f : 1.2f);   // sucked in where you vanish, flung out where you appear
                    stars.Play();
                }
                dark = true;
                lines = GetComponentsInChildren<LineRenderer>(true);
                return;
            }
            switch (style)
            {
                case 1:   // PORTAL: blue where you go in, orange where you come out
                    NeonDraw.Line(a, "Portal", NeonDraw.Hdr(new Color(0.3f, 0.6f, 1f), 2.5f), 0.1f, true, Oval(0.45f, 1.2f), 25);
                    NeonDraw.Line(b, "Portal", NeonDraw.Hdr(new Color(1f, 0.55f, 0.15f), 2.5f), 0.1f, true, Oval(0.45f, 1.2f), 25);
                    break;
                case 2:   // SMOKE puffs
                    for (int i = 0; i < 5; i++)
                    {
                        Vector2 o = Random.insideUnitCircle * 0.5f;
                        NeonDraw.Line(a, "Puff", NeonDraw.Hdr(c, 1.4f, 0.8f), 0.08f, true, NeonDraw.CirclePoints(o, 0.35f, 12), 25);
                        NeonDraw.Line(b, "Puff", NeonDraw.Hdr(c, 1.4f, 0.8f), 0.08f, true, NeonDraw.CirclePoints(-o, 0.35f, 12), 25);
                    }
                    break;
                case 3:   // PIXELS: squares flying apart (and together where you appear)
                    for (int i = 0; i < 10; i++)
                    {
                        Vector2 o = Random.insideUnitCircle * 0.9f;
                        NeonDraw.Line(a, "Pixel", NeonDraw.Hdr(c, 2.2f), 0.06f, true, NeonDraw.RectPoints(o, new Vector2(0.18f, 0.18f)), 25);
                        NeonDraw.Line(b, "Pixel", NeonDraw.Hdr(c, 2.2f), 0.06f, true, NeonDraw.RectPoints(o, new Vector2(0.18f, 0.18f)), 25);
                    }
                    break;
                case 4:   // BEAM from the sky
                    NeonDraw.Line(a, "Beam", NeonDraw.Hdr(c, 2f, 0.6f), 1f, false, new[] { new Vector3(0f, -1f), new Vector3(0f, 14f) }, 25);
                    NeonDraw.Line(b, "Beam", NeonDraw.Hdr(c, 2f, 0.6f), 1f, false, new[] { new Vector3(0f, -1f), new Vector3(0f, 14f) }, 25);
                    break;
                case 5:   // BLACK HOLE: a spiral
                    NeonDraw.Line(a, "Spiral", NeonDraw.Hdr(c, 2.4f), 0.07f, false, Spiral(1.1f), 25);
                    NeonDraw.Line(b, "Spiral", NeonDraw.Hdr(c, 2.4f), 0.07f, false, Spiral(1.1f), 25);
                    break;
                case 6:   // GLITCH: red / green / blue copies of your outline, shifted
                {
                    Color[] rgb = { new Color(1f, 0.2f, 0.25f), new Color(0.3f, 1f, 0.4f), new Color(0.3f, 0.5f, 1f) };
                    for (int i = 0; i < 3; i++)
                    {
                        var r = NeonDraw.RectPoints(new Vector2((i - 1) * 0.15f, 0f), new Vector2(0.8f, 1.9f));
                        NeonDraw.Line(a, "Glitch", NeonDraw.Hdr(rgb[i], 2.2f), 0.06f, true, r, 25);
                        NeonDraw.Line(b, "Glitch", NeonDraw.Hdr(rgb[i], 2.2f), 0.06f, true, r, 25);
                    }
                    break;
                }
                case 7:   // CONFETTI
                {
                    Color[] cc = { new Color(1f, 0.4f, 0.75f), new Color(1f, 0.85f, 0.25f), new Color(0.3f, 0.9f, 1f), new Color(0.35f, 1f, 0.45f) };
                    for (int i = 0; i < 16; i++)
                    {
                        Vector2 o = Random.insideUnitCircle * 1.3f;
                        var bit = new[] { new Vector3(o.x, o.y), new Vector3(o.x + 0.12f, o.y + 0.06f) };
                        NeonDraw.Line(i % 2 == 0 ? a : b, "Bit", NeonDraw.Hdr(cc[i % cc.Length], 2.2f), 0.06f, false, bit, 25);
                    }
                    Explosion.Spawn(to, c, 1.4f, 0.35f);
                    break;
                }
                case 8:   // LIGHTNING DASH: a jagged line from there to here
                {
                    var pts = new Vector3[10];
                    for (int i = 0; i < pts.Length; i++)
                    {
                        float t = i / (float)(pts.Length - 1);
                        pts[i] = Vector3.Lerp(from, to, t) + (i == 0 || i == pts.Length - 1 ? Vector3.zero : new Vector3(0f, Random.Range(-0.5f, 0.5f), 0f));
                    }
                    var lr = NeonDraw.Line(transform, "Dash", NeonDraw.Hdr(c, 2.8f), 0.12f, false, pts, 25);
                    lr.useWorldSpace = true;
                    break;
                }
                default:  // RAINBOW WARP: rainbow stripes from there to here
                {
                    Color[] rb = { new Color(1f, 0.25f, 0.3f), new Color(1f, 0.6f, 0.15f), new Color(1f, 0.92f, 0.25f), new Color(0.35f, 1f, 0.45f), new Color(0.3f, 0.6f, 1f), new Color(0.7f, 0.4f, 1f) };
                    for (int i = 0; i < rb.Length; i++)
                    {
                        float y = 0.4f - i * 0.15f;
                        var lr = NeonDraw.Line(transform, "Stripe", NeonDraw.Hdr(rb[i], 2.2f), 0.12f, false, new[] { from + new Vector3(0f, y), to + new Vector3(0f, y) }, 25);
                        lr.useWorldSpace = true;
                    }
                    break;
                }
            }
            lines = GetComponentsInChildren<LineRenderer>();
        }

        static Vector3[] Oval(float rx, float ry)
        {
            var p = NeonDraw.CirclePoints(Vector2.zero, 1f, 20);
            for (int i = 0; i < p.Length; i++) p[i] = new Vector3(p[i].x * rx, p[i].y * ry, 0f);
            return p;
        }

        static Vector3[] Spiral(float r)
        {
            var p = new Vector3[40];
            for (int i = 0; i < p.Length; i++)
            {
                float t = i / (float)(p.Length - 1), ang = t * Mathf.PI * 6f;
                p[i] = new Vector3(Mathf.Cos(ang) * r * t, Mathf.Sin(ang) * r * t, 0f);
            }
            return p;
        }

        void Update()
        {
            age += Time.deltaTime;
            if (age >= Life) { Destroy(gameObject); return; }
            float k = age / Life;
            if (dark)
            {
                // the galaxy turns, swallowing you on one side and spreading out on the other
                a.localRotation = Quaternion.Euler(0f, 0f, age * 400f); b.localRotation = Quaternion.Euler(0f, 0f, -age * 400f);
                a.localScale = Vector3.one * (1f - k); b.localScale = Vector3.one * Mathf.Min(1f, k * 1.6f);
            }
            else
            // where you vanish things shrink / scatter; where you appear they grow in
            switch (style)
            {
                case 3: case 7:
                    a.localScale = Vector3.one * (1f + k * 1.5f);
                    b.localScale = Vector3.one * Mathf.Max(0.05f, 1.6f - k * 1.5f);
                    break;
                case 5:
                    a.localRotation = Quaternion.Euler(0f, 0f, age * 720f); b.localRotation = Quaternion.Euler(0f, 0f, -age * 720f);
                    a.localScale = Vector3.one * (1f - k); b.localScale = Vector3.one * k * 1.2f;
                    break;
                case 6:
                    a.localPosition = new Vector3(Random.Range(-0.2f, 0.2f), 0f, 0f); b.localPosition = new Vector3(Random.Range(-0.2f, 0.2f), 0f, 0f);
                    break;
                default:
                    a.localScale = new Vector3(1f, 1f - k * 0.5f, 1f);
                    b.localScale = new Vector3(1f, 0.5f + k * 0.5f, 1f);
                    break;
            }
            float w = 1f - k;
            foreach (var lr in lines) if (lr != null) lr.widthMultiplier = Mathf.Max(0.01f, w) * BaseWidth(lr);
        }

        float BaseWidth(LineRenderer lr)
        {
            float bw;
            if (!baseWidths.TryGetValue(lr, out bw)) { bw = lr.widthMultiplier; baseWidths[lr] = bw; }
            return bw;
        }

        readonly System.Collections.Generic.Dictionary<LineRenderer, float> baseWidths = new System.Collections.Generic.Dictionary<LineRenderer, float>();
    }
    /// <summary>DARK MAGE soap: a page of the spell book flipping over and over.</summary>
    public class PageFlip : MonoBehaviour
    {
        public Transform page;
        float t;

        void Update()
        {
            if (page == null) return;
            t += Time.deltaTime;
            // squash it across the spine: right page, edge-on, left page, and back
            page.localScale = new Vector3(Mathf.Cos(t * 9f), 1f, 1f);
        }
    }
    /// <summary>
    /// SPARTAN: a flaming spear falls out of the sky and sticks into the ground (lightning, and where a teleport
    /// lands): a gold flash, a ring, sparks; it stays a moment, then fades.
    /// </summary>
    public class FallingSpear : MonoBehaviour
    {
        const float Height = 14f, DropSeconds = 0.22f;
        float age, stay;
        Transform spear;
        LineRenderer[] lines;
        bool landed;

        /// <summary>`ground` = where the tip goes in; `stay` = seconds it stays stuck.</summary>
        public static void Drop(Vector3 ground, float stay)
        {
            var go = new GameObject("FallingSpear");
            go.transform.position = ground;
            var f = go.AddComponent<FallingSpear>();
            f.stay = stay;
            f.spear = new GameObject("Spear").transform;
            f.spear.SetParent(go.transform, false);
            f.spear.localRotation = Quaternion.Euler(0f, 0f, -12f);   // leaning a little, as if thrown
            NeonDraw.Line(f.spear, "Shaft", NeonDraw.Hdr(Cosmetics.Bronze, 2f), 0.07f, false, new[] { new Vector3(0f, 0.25f), new Vector3(0f, 2.4f) }, 30);
            NeonDraw.Line(f.spear, "Tip", NeonDraw.Hdr(Cosmetics.SpartaGold, 2.6f), 0.06f, true, new[] { new Vector3(0f, 0f), new Vector3(0.1f, 0.18f), new Vector3(0f, 0.36f), new Vector3(-0.1f, 0.18f) }, 31);
            var fire = Particles.Motes(f.spear, new Vector3(0f, 0.3f, 0f), 40f, 0.08f, new Color(1f, 0.5f, 0.15f), 31);   // the tip burns
            var fm = fire.main;
            fm.gravityModifier = -0.4f;
            f.spear.localPosition = new Vector3(0f, Height, 0f);
            f.lines = go.GetComponentsInChildren<LineRenderer>();
        }

        void Update()
        {
            age += Time.deltaTime;
            float t = Mathf.Clamp01(age / DropSeconds);
            spear.localPosition = new Vector3(0f, Height * (1f - t * t) - 0.25f * t, 0f);   // the tip ends a little in the ground
            if (t >= 1f && !landed)
            {
                landed = true;
                Explosion.Spawn(transform.position, Cosmetics.SpartaGold, 1.8f, 0.35f);
                Particles.Burst(transform.position, Cosmetics.HotGold, 14, 5f, 0.18f, 0.5f, Particles.Tex.Spark, 0.8f);
                Particles.Burst(transform.position, new Color(0.6f, 0.45f, 0.3f, 0.6f), 8, 2f, 0.7f, 0.7f, Particles.Tex.Smoke, 0f, 29);   // dust
            }
            float fadeStart = DropSeconds + stay;
            if (age > fadeStart)
            {
                float k = Mathf.Clamp01((age - fadeStart) / 0.3f);
                foreach (var lr in lines) if (lr != null) lr.widthMultiplier = Mathf.Max(0.001f, (1f - k) * (lr.name == "Shaft" ? 0.07f : 0.06f));
                if (k >= 1f) Destroy(gameObject);
            }
        }
    }

    /// <summary>SPARTAN soap: the dropped shield slowly rocking on its back.</summary>
    public class Rocker : MonoBehaviour
    {
        float t;
        void Update() { t += Time.deltaTime; transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 3f) * 6f); }
    }

    /// <summary>SPARTAN boxes: a little shield spinning on its vertical axis.</summary>
    public class SpinY : MonoBehaviour
    {
        float t;
        void Update() { t += Time.deltaTime; transform.localScale = new Vector3(Mathf.Cos(t * 2.2f), 1f, 1f); }
    }

    /// <summary>DOUBLE JUMP and SECOND LIFE styles: what everyone sees when a runner uses them.</summary>
    public static class JumpLifeFx
    {
        static GameObject Root(string name, Vector3 at, float life)
        {
            var go = new GameObject(name);
            go.transform.position = at;
            go.AddComponent<Fader>().life = life;
            return go;
        }

        static void L(GameObject go, Color c, float w, bool loop, params Vector3[] pts) { NeonDraw.Line(go.transform, "L", NeonDraw.Hdr(c, 2.4f), w, loop, pts, 24); }

        /// <summary>The second jump in the air (`feet` = under the runner's feet).</summary>
        public static void DoubleJump(Vector3 feet, int style)
        {
            Color c = Cosmetics.ColorOf(CosmeticSlot.DoubleJump, style);
            if (Cosmetics.IsDarkMage(CosmeticSlot.DoubleJump, style))
            {
                // stone slabs appear under his feet, he pushes off them, they vanish a second later
                var go = Root("Bricks", feet, 1f);
                for (int i = -1; i <= 1; i++)
                {
                    var center = new Vector2(i * 0.42f, -0.12f + Mathf.Abs(i) * 0.05f);
                    NeonDraw.Fill(go.transform, "Slab", center, new Vector2(0.38f, 0.2f), new Color(Cosmetics.DarkBlue.r, Cosmetics.DarkBlue.g, Cosmetics.DarkBlue.b, 0.95f), 23);
                    NeonDraw.Line(go.transform, "Edge", NeonDraw.Hdr(Cosmetics.DarkLight, 2.4f), 0.04f, true, NeonDraw.RectPoints(center, new Vector2(0.38f, 0.2f)), 24);
                }
                Particles.Burst(feet, Cosmetics.DarkLight, 10, 2f, 0.12f, 0.4f, Particles.Tex.Spark);
                return;
            }
            if (Cosmetics.IsSpartan(CosmeticSlot.DoubleJump, style))
            {
                // a shield appears under the feet, he springs off it, it drops away
                var go = Root("Shield", feet, 1f);
                go.GetComponent<Fader>().fall = 6f;
                var rim = NeonDraw.CirclePoints(Vector2.zero, 1f, 18);
                for (int i = 0; i < rim.Length; i++) rim[i] = new Vector3(rim[i].x * 0.45f, -0.08f + rim[i].y * 0.1f, 0f);
                NeonDraw.Line(go.transform, "Disc", NeonDraw.Hdr(Cosmetics.SpartaRed, 1.8f), 0.14f, true, rim, 23);
                NeonDraw.Line(go.transform, "Rim", NeonDraw.Hdr(Cosmetics.SpartaGold, 2.4f), 0.05f, true, rim, 24);
                Particles.Burst(feet, Cosmetics.HotGold, 10, 3f, 0.1f, 0.4f, Particles.Tex.Spark);
                return;
            }
            switch (style)
            {
                case 1:   // WINGS: a pair flapping down once
                {
                    var go = Root("Wings", feet + new Vector3(0f, 1f, 0f), 0.45f);
                    go.GetComponent<Fader>().flap = true;
                    L(go, c, 0.06f, false, new Vector3(-0.1f, 0f), new Vector3(-0.6f, 0.35f), new Vector3(-0.9f, 0.1f), new Vector3(-0.5f, 0.05f), new Vector3(-0.1f, -0.1f));
                    L(go, c, 0.06f, false, new Vector3(-0.1f, 0f), new Vector3(-0.45f, 0.5f), new Vector3(-0.75f, 0.45f));
                    break;
                }
                case 2: Particles.Burst(feet, new Color(0.95f, 0.97f, 1f, 0.8f), 10, 1.5f, 0.6f, 0.6f, Particles.Tex.Smoke); break;                   // CLOUD
                case 3: Particles.Burst(feet, c, 22, 6f, 0.16f, 0.4f, Particles.Tex.Spark, 2f); Particles.Burst(feet, new Color(1f, 0.8f, 0.3f), 8, 2f, 0.5f, 0.3f, Particles.Tex.Flame); break;   // ROCKET
                case 4: Particles.Burst(feet, c, 14, 4f, 0.25f, 0.6f, Particles.Tex.Star); break;                                                     // STARS
                case 5:   // SPRING: a coil under the feet
                {
                    var go = Root("Spring", feet, 0.5f);
                    var pts = new Vector3[9];
                    for (int i = 0; i < pts.Length; i++) pts[i] = new Vector3(i % 2 == 0 ? -0.15f : 0.15f, -0.05f - i * 0.07f, 0f);
                    L(go, c, 0.05f, false, pts);
                    break;
                }
                case 6:   // BUBBLE: a bubble round the feet that pops
                {
                    var go = Root("Bubble", feet + new Vector3(0f, 0.3f, 0f), 0.3f);
                    go.GetComponent<Fader>().grow = 1.6f;
                    L(go, c, 0.04f, true, NeonDraw.CirclePoints(Vector2.zero, 0.45f, 20));
                    Particles.Burst(feet + new Vector3(0f, 0.3f, 0f), c, 12, 4f, 0.08f, 0.3f, Particles.Tex.Spark);
                    break;
                }
                case 7:   // LIGHTNING: a zap under the feet
                {
                    var go = Root("Zap", feet, 0.3f);
                    L(go, c, 0.06f, false, new Vector3(0f, 0f), new Vector3(0.15f, -0.3f), new Vector3(-0.1f, -0.45f), new Vector3(0.1f, -0.8f));
                    Particles.Burst(feet, c, 10, 4f, 0.1f, 0.3f, Particles.Tex.Spark);
                    break;
                }
                case 8:   // RINGS: two rings spreading out
                    for (int k = 0; k < 2; k++)
                    {
                        var go = Root("Ring", feet - new Vector3(0f, 0.1f * k, 0f), 0.5f);
                        go.GetComponent<Fader>().grow = 2.2f + k;
                        var ring = NeonDraw.CirclePoints(Vector2.zero, 1f, 18);
                        for (int i = 0; i < ring.Length; i++) ring[i] = new Vector3(ring[i].x * 0.3f, ring[i].y * 0.08f, 0f);
                        L(go, c, 0.04f, true, ring);
                    }
                    break;
                case 9: Particles.Burst(feet, c, 12, 2f, 0.14f, 1.2f, Particles.Tex.Square, 0.25f); break;                                         // FEATHERS
                default: Particles.Burst(feet, BoxEffects.ColorOf(BoxEffect.DoubleJump), 10, 3f, 0.12f, 0.35f, Particles.Tex.Spark); break;      // DEFAULT
            }
        }

        /// <summary>SECOND LIFE: the runner comes back at `spot` (its centre).</summary>
        public static void SecondLife(Vector3 spot, int style)
        {
            Color c = Cosmetics.ColorOf(CosmeticSlot.SecondLife, style);
            Vector3 feet = spot + new Vector3(0f, -0.92f, 0f);
            if (Cosmetics.IsDarkMage(CosmeticSlot.SecondLife, style))
            {
                // a spell book lies open on the ground and he climbs out of it, runes rising
                var go = Root("Book", feet, 1.4f);
                Color dl = Cosmetics.DarkLight;
                NeonDraw.Fill(go.transform, "Cover", new Vector2(0f, 0.06f), new Vector2(1.4f, 0.12f), new Color(Cosmetics.DarkBlue.r, Cosmetics.DarkBlue.g, Cosmetics.DarkBlue.b, 0.95f), 23);
                L(go, dl, 0.05f, false, new Vector3(-0.7f, 0.05f), new Vector3(0f, 0.15f), new Vector3(0.7f, 0.05f));
                L(go, dl, 0.04f, false, new Vector3(-0.65f, 0.12f), new Vector3(0f, 0.25f), new Vector3(0.65f, 0.12f));
                Particles.Burst(spot, dl, 24, 3f, 0.14f, 1f, Particles.Tex.Spark, -0.5f);
                Particles.Burst(feet, new Color(0.35f, 0.4f, 1f, 0.8f), 12, 1.5f, 0.5f, 0.8f, Particles.Tex.Flame, -0.6f);
                return;
            }
            if (Cosmetics.IsSpartan(CosmeticSlot.SecondLife, style))
            {
                // a shield on the ground, a gold beam out of it, and the warrior rises
                var go = Root("Shield", feet, 1.3f);
                var rim = NeonDraw.CirclePoints(Vector2.zero, 1f, 18);
                for (int i = 0; i < rim.Length; i++) rim[i] = new Vector3(rim[i].x * 0.6f, 0.08f + rim[i].y * 0.12f, 0f);
                NeonDraw.Line(go.transform, "Disc", NeonDraw.Hdr(Cosmetics.SpartaRed, 1.8f), 0.18f, true, rim, 23);
                NeonDraw.Line(go.transform, "Rim", NeonDraw.Hdr(Cosmetics.SpartaGold, 2.4f), 0.06f, true, rim, 24);
                L(go, Cosmetics.HotGold, 0.5f, false, new Vector3(0f, 0.1f), new Vector3(0f, 6f));
                Particles.GoldShards(spot);
                return;
            }
            switch (style)
            {
                case 1: Particles.Burst(feet, new Color(1f, 0.55f, 0.15f), 26, 5f, 0.5f, 0.8f, Particles.Tex.Flame, -1.5f); break;    // PHOENIX
                case 2:   // ANGEL: a halo and wings
                {
                    var go = Root("Angel", spot, 1.2f);
                    go.GetComponent<Fader>().rise = 0.5f;
                    var halo = NeonDraw.CirclePoints(Vector2.zero, 1f, 16);
                    for (int i = 0; i < halo.Length; i++) halo[i] = new Vector3(halo[i].x * 0.25f, 1.05f + halo[i].y * 0.06f, 0f);
                    L(go, new Color(1f, 0.9f, 0.4f), 0.05f, true, halo);
                    L(go, c, 0.05f, false, new Vector3(-0.15f, 0.4f), new Vector3(-0.7f, 0.8f), new Vector3(-0.85f, 0.3f), new Vector3(-0.15f, 0.2f));
                    L(go, c, 0.05f, false, new Vector3(0.15f, 0.4f), new Vector3(0.7f, 0.8f), new Vector3(0.85f, 0.3f), new Vector3(0.15f, 0.2f));
                    break;
                }
                case 3: Particles.Burst(spot, c, 18, 2.5f, 0.22f, 1f, Particles.Tex.Star, -0.6f); break;                                // HEARTS
                case 4: Particles.Burst(spot, c, 30, 4f, 0.16f, 0.6f, Particles.Tex.Square); break;                                    // PIXELS
                case 5:   // GRAVE: a tombstone behind the spot
                {
                    var go = Root("Grave", feet + new Vector3(-0.6f, 0f, 0f), 1.4f);
                    L(go, c, 0.06f, false, new Vector3(-0.3f, 0f), new Vector3(-0.3f, 0.7f), new Vector3(0f, 0.9f), new Vector3(0.3f, 0.7f), new Vector3(0.3f, 0f));
                    L(go, c, 0.05f, false, new Vector3(0f, 0.25f), new Vector3(0f, 0.65f));
                    L(go, c, 0.05f, false, new Vector3(-0.12f, 0.52f), new Vector3(0.12f, 0.52f));
                    Particles.Burst(feet, new Color(0.5f, 0.4f, 0.3f, 0.8f), 10, 1.5f, 0.4f, 0.6f, Particles.Tex.Smoke);
                    break;
                }
                case 6:   // RESPAWN BEAM: a beam from the sky
                {
                    var go = Root("Beam", feet, 0.8f);
                    L(go, c, 0.6f, false, new Vector3(0f, 0f), new Vector3(0f, 9f));
                    break;
                }
                case 7: Particles.Burst(spot, c, 16, 3f, 0.6f, 0.5f, Particles.Tex.Smoke); break;                                       // CLONE (a puff as the copy pops in)
                case 8:   // REWIND: VHS lines across
                {
                    var go = Root("Rewind", spot, 0.7f);
                    for (int k = -1; k <= 1; k++) L(go, k == 0 ? Color.white : c, 0.05f, false, new Vector3(-2f, k * 0.35f), new Vector3(2f, k * 0.35f));
                    break;
                }
                case 9:   // BALLOON: floats off upwards
                {
                    var go = Root("Balloon", spot + new Vector3(0f, 0.9f, 0f), 1.6f);
                    go.GetComponent<Fader>().rise = 2f;
                    L(go, c, 0.06f, true, NeonDraw.CirclePoints(new Vector2(0f, 0.6f), 0.3f, 16));
                    L(go, Color.white, 0.025f, false, new Vector3(0f, 0.3f), new Vector3(0.05f, 0f), new Vector3(0f, -0.3f));
                    break;
                }
            }
        }
    }

    /// <summary>A short-lived effect: it can drop (`fall`), rise, grow or flap once, and shrinks away at the end of its life.</summary>
    public class Fader : MonoBehaviour
    {
        public float life = 1f, fall, rise, grow = 1f;
        public bool flap;
        float age, vy;
        Vector3 baseScale;

        void Start() { baseScale = transform.localScale; }

        void Update()
        {
            age += Time.deltaTime;
            float u = Mathf.Clamp01(age / life);
            vy -= fall * Time.deltaTime;
            transform.position += new Vector3(0f, (vy + rise) * Time.deltaTime, 0f);
            float s = Mathf.Lerp(1f, grow, u) * (u > 0.75f ? (1f - u) / 0.25f : 1f);
            float flapY = flap ? Mathf.Cos(u * Mathf.PI) : 1f;   // the wings beat down once
            transform.localScale = new Vector3(baseScale.x * s, baseScale.y * s * flapY, 1f);
            if (u >= 1f) Destroy(gameObject);
        }
    }
}
