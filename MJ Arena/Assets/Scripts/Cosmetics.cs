using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    /// <summary>The joints of a stickman in its local space (what StickmanVisual draws), for the outfit on top.</summary>
    public struct StickPose
    {
        public Vector2 hip, neck, shoulder, head;
        public Vector2 kneeF, footF, kneeB, footB;      // front / back leg
        public Vector2 elbowF, handF, elbowB, handB;    // front / back arm

        /// <summary>A two-part limb from its root. Angles are measured from straight down; positive = forward (+x).</summary>
        public static void Limb(Vector2 root, float a1, float len1, float a2, float len2, out Vector2 mid, out Vector2 end)
        {
            mid = root + new Vector2(Mathf.Sin(a1), -Mathf.Cos(a1)) * len1;
            end = mid + new Vector2(Mathf.Sin(a2), -Mathf.Cos(a2)) * len2;
        }

        /// <summary>A pose from the hips, the neck and the limb angles (thigh / knee bend, upper arm / elbow bend),
        /// the same way StickmanVisual builds its own.</summary>
        public static StickPose Make(Vector2 hip, Vector2 neck, float tF, float kF, float tB, float kB, float aF, float eF, float aB, float eB)
        {
            var p = new StickPose();
            p.hip = hip;
            p.neck = neck;
            p.shoulder = Vector2.Lerp(hip, neck, 0.9f);
            p.head = neck + (neck - hip).normalized * (StickmanVisual.HeadR + 0.03f);
            Limb(hip, tF, StickmanVisual.Thigh, tF - kF, StickmanVisual.Shin, out p.kneeF, out p.footF);
            Limb(hip, tB, StickmanVisual.Thigh, tB - kB, StickmanVisual.Shin, out p.kneeB, out p.footB);
            Limb(p.shoulder, aF, StickmanVisual.UpperArm, aF + eF, StickmanVisual.Forearm, out p.elbowF, out p.handF);
            Limb(p.shoulder, aB, StickmanVisual.UpperArm, aB + eB, StickmanVisual.Forearm, out p.elbowB, out p.handB);
            return p;
        }

        /// <summary>Standing still.</summary>
        public static StickPose Standing()
        {
            return Make(new Vector2(0f, StickmanVisual.HipY), new Vector2(0f, StickmanVisual.NeckY), 0.12f, 0f, -0.12f, 0f, 0.25f, 0.2f, -0.25f, 0.2f);
        }

        /// <summary>Waiting in the room: breathing, now and then a wave or a stretch; `ready` = dancing.
        /// `seed` keeps the cards out of step.</summary>
        public static StickPose Waiting(float t, float seed, bool ready)
        {
            float hipY = StickmanVisual.HipY, neckY = StickmanVisual.NeckY;
            if (ready)
            {
                // the victory dance: arms up and waving, feet stepping
                float ph = (t + seed) * Mathf.PI * 2f * 1.6f, s = Mathf.Sin(ph), c = Mathf.Cos(ph);
                float drop = Mathf.Abs(s) * 0.05f;
                return Make(new Vector2(0f, hipY - drop), new Vector2(0f, neckY - drop),
                    0.25f + s * 0.25f, Mathf.Max(0f, s) * 0.9f, -0.25f + s * 0.25f, Mathf.Max(0f, -s) * 0.9f,
                    2.6f + c * 0.35f, -0.9f - c * 0.5f, -2.6f + c * 0.35f, 0.9f - c * 0.5f);
            }
            float bob = Mathf.Sin((t + seed) * 2.2f) * 0.02f;
            float cycle = Mathf.Repeat(t + seed * 3f, 7f);
            Vector2 hip = new Vector2(0f, hipY + bob), neck = new Vector2(0f, neckY + bob * 1.5f);
            if (cycle > 3.5f && cycle < 5f)
            {
                // a wave
                float w = Mathf.Sin(t * 12f) * 0.45f;
                return Make(hip, neck, 0.12f, 0f, -0.12f, 0f, 2.6f, -0.3f + w, -0.25f, 0.2f);
            }
            if (cycle > 5.5f && cycle < 6.6f)
            {
                // a big stretch, on tiptoes
                float k = Mathf.Sin((cycle - 5.5f) / 1.1f * Mathf.PI);
                return Make(hip + new Vector2(0f, 0.04f * k), neck + new Vector2(0f, 0.06f * k), 0.08f, 0f, -0.08f, 0f,
                    Mathf.Lerp(0.25f, 2.95f, k), 0f, Mathf.Lerp(-0.25f, -2.95f, k), 0f);
            }
            return Make(hip, neck, 0.12f, 0f, -0.12f, 0f, 0.25f + bob * 3f, 0.2f, -0.25f - bob * 3f, 0.2f);
        }
    }

    /// <summary>What can be styled: the stickman (CHARACTER tab) and the box effects (EFFECTS tab).</summary>
    public enum CosmeticSlot { Head, Top, Pants, Gloves, Shoes, Trail, Shield, Lightning, Soap, Freeze, Teleport, Fog, Boxes, Go, Obstacles, Ready, Doors, DoubleJump, SecondLife }

    /// <summary>
    /// A whole outfit: one style (0 = none / classic) per slot, packed 4 bits per slot into two longs (16 slots
    /// each), so it travels over the network as two fields (`NetPlayer.LookCode`, `LookCode2`).
    /// </summary>
    public struct Look
    {
        public long code, code2;
        public Look(long code) { this.code = code; code2 = 0; }
        public Look(long code, long code2) { this.code = code; this.code2 = code2; }

        public int this[CosmeticSlot slot]
        {
            get
            {
                int i = (int)slot;
                return i < 16 ? (int)((code >> (i * 4)) & 0xF) : (int)((code2 >> ((i - 16) * 4)) & 0xF);
            }
            set
            {
                int i = (int)slot;
                long v = Mathf.Clamp(value, 0, Cosmetics.Spartan(slot)) & 0xF;
                if (i < 16) { int shift = i * 4; code = (code & ~(0xFL << shift)) | (v << shift); }
                else { int shift = (i - 16) * 4; code2 = (code2 & ~(0xFL << shift)) | (v << shift); }
            }
        }

        public bool Same(Look o) { return code == o.code && code2 == o.code2; }

        public static readonly Look Classic = new Look(0, 0);
    }

    /// <summary>All the styles: names, colours, your saved outfit, random outfits for bots.</summary>
    public static class Cosmetics
    {
        public const int Slots = 19;   // 4 bits each: the first 16 in Look.code, the rest in Look.code2
        /// <summary>Styles per CHARACTER slot and the shield (besides 0 = none / classic).</summary>
        public const int Styles = 10;
        const string SaveKey = "MJArena.Look2", SaveKey2 = "MJArena.Look3";

        /// <summary>The CHARACTER tab, then the EFFECTS tab.</summary>
        public static readonly CosmeticSlot[] CharacterSlots = { CosmeticSlot.Head, CosmeticSlot.Top, CosmeticSlot.Pants, CosmeticSlot.Gloves, CosmeticSlot.Shoes, CosmeticSlot.Trail, CosmeticSlot.Ready };
        public static readonly CosmeticSlot[] EffectSlots = { CosmeticSlot.Shield, CosmeticSlot.Lightning, CosmeticSlot.Soap, CosmeticSlot.Freeze, CosmeticSlot.Teleport, CosmeticSlot.Fog, CosmeticSlot.DoubleJump, CosmeticSlot.SecondLife };
        /// <summary>The OBSTACLES tab: how the track looks on your own screen only.</summary>
        // (no OBSTACLES theme any more - developer 2026-11-14; the slot stays in Look so saved / networked looks don't shift)
        public static readonly CosmeticSlot[] TrackSlots = { CosmeticSlot.Boxes, CosmeticSlot.Go, CosmeticSlot.Doors };

        /// <summary>How many choices a slot has, the default / none included.</summary>
        public static int StyleCount(CosmeticSlot s) { return names[(int)s].Length + (DarkMageUnlocked ? 1 : 0) + (SpartanUnlocked ? 1 : 0); }

        /// <summary>The style after (dir = 1) or before (-1) this one among those you can pick (locked secret sets skipped).</summary>
        public static int NextStyle(CosmeticSlot s, int style, int dir)
        {
            int total = names[(int)s].Length + 2;   // normal styles, DARK MAGE, SPARTAN
            for (int k = 0; k < total; k++)
            {
                style = (style + dir + total) % total;
                if (style == DarkMage(s) && !DarkMageUnlocked) continue;
                if (style == Spartan(s) && !SpartanUnlocked) continue;
                return style;
            }
            return 0;
        }

        // ---------- DARK MAGE: a secret set, one extra style at the end of every slot ----------

        const string DarkMageKey = "MJArena.DarkMage";
        /// <summary>The nickname that unlocks it (exactly, case and all).</summary>
        public const string DarkMageCode = "XS777";
        /// <summary>The colours of the set: a dark-blue body with a light-blue glowing edge.</summary>
        public static readonly Color DarkBlue = new Color(0.1f, 0.14f, 0.45f), DarkLight = new Color(0.45f, 0.78f, 1f);

        /// <summary>The DARK MAGE style of a slot (the one after its normal styles).</summary>
        public static int DarkMage(CosmeticSlot s) { return names[(int)s].Length; }
        public static bool IsDarkMage(CosmeticSlot s, int style) { return style == DarkMage(s); }

        /// <summary>Typed the secret code once: the DARK MAGE styles show up in Customize from then on.</summary>
        public static bool DarkMageUnlocked { get { return PlayerPrefs.GetInt(DarkMageKey, 0) == 1; } }

        // ---------- SPARTAN: the second secret set, one more style after DARK MAGE ----------

        const string SpartanKey = "MJArena.Spartan";
        /// <summary>The code that unlocks it (exactly, case and all). Longer than a nickname: the name field accepts codes.</summary>
        public const string SpartanCode = "aemilius_termopilis";
        /// <summary>The colours of the set: Spartan red with a gold glowing edge, bronze, white-hot gold for sparks.</summary>
        public static readonly Color SpartaRed = new Color(0.84f, 0.15f, 0.18f), SpartaGold = new Color(1f, 0.79f, 0.29f),
            Bronze = new Color(0.8f, 0.5f, 0.2f), HotGold = new Color(1f, 0.95f, 0.72f);

        public static int Spartan(CosmeticSlot s) { return names[(int)s].Length + 1; }
        public static bool IsSpartan(CosmeticSlot s, int style) { return style == Spartan(s); }
        public static bool SpartanUnlocked { get { return PlayerPrefs.GetInt(SpartanKey, 0) == 1; } }

        /// <summary>The secret sets, unlocked by typing their code in a nickname field.</summary>
        public enum SecretSet { None, DarkMage, Spartan }

        /// <summary>A secret code typed in a nickname field? Unlocks that set for good and puts it all on.
        /// `fresh` = it wasn't unlocked before. The code is never used as a name.</summary>
        public static SecretSet TryCode(string typed, out bool fresh)
        {
            fresh = false;
            string t = typed == null ? "" : typed.Trim();
            if (t == DarkMageCode)
            {
                fresh = !DarkMageUnlocked;
                PlayerPrefs.SetInt(DarkMageKey, 1);
                Wear(SecretSet.DarkMage);
                return SecretSet.DarkMage;
            }
            if (t == SpartanCode)
            {
                fresh = !SpartanUnlocked;
                PlayerPrefs.SetInt(SpartanKey, 1);
                Wear(SecretSet.Spartan);
                return SecretSet.Spartan;
            }
            return SecretSet.None;
        }

        /// <summary>The ...SET buttons: every slot to that set's piece.</summary>
        public static void Wear(SecretSet set)
        {
            var l = Mine;
            for (int i = 0; i < Slots; i++)
            {
                var s = (CosmeticSlot)i;
                l[s] = set == SecretSet.Spartan ? Spartan(s) : DarkMage(s);
            }
            mine = l;
            Save(l);
        }

        static void Save(Look l)
        {
            PlayerPrefs.SetString(SaveKey, l.code.ToString());
            PlayerPrefs.SetString(SaveKey2, l.code2.ToString());
            PlayerPrefs.Save();
        }

        public static void WearDarkMage() { Wear(SecretSet.DarkMage); }

        /// <summary>The secret set worn in full (every slot), or None. The whole set brings its own music,
        /// sounds and room animation.</summary>
        public static SecretSet FullSet(Look l)
        {
            bool dark = true, sparta = true;
            for (int i = 0; i < Slots; i++)
            {
                var s = (CosmeticSlot)i;
                if (s >= CosmeticSlot.Ready || s == CosmeticSlot.Obstacles) continue;   // slots added later (and the retired OBSTACLES theme) don't decide it
                dark &= l[s] == DarkMage(s);
                sparta &= l[s] == Spartan(s);
            }
            return dark ? SecretSet.DarkMage : (sparta ? SecretSet.Spartan : SecretSet.None);
        }

        public static string SlotTitle(CosmeticSlot s)
        {
            switch (s)
            {
                case CosmeticSlot.Head: return "HAIR / HAT";
                case CosmeticSlot.Top: return "TOP";
                case CosmeticSlot.Pants: return "PANTS";
                case CosmeticSlot.Gloves: return "GLOVES";
                case CosmeticSlot.Shoes: return "SHOES";
                case CosmeticSlot.Trail: return "TRAIL";
                case CosmeticSlot.Shield: return "SHIELD";
                case CosmeticSlot.Lightning: return "LIGHTNING";
                case CosmeticSlot.Soap: return "SOAP";
                case CosmeticSlot.Freeze: return "FREEZE";
                case CosmeticSlot.Teleport: return "TELEPORT";
                case CosmeticSlot.Fog: return "FOG";
                case CosmeticSlot.Boxes: return "BOXES";
                case CosmeticSlot.Go: return "GO";
                case CosmeticSlot.Ready: return "READY";
                case CosmeticSlot.Doors: return "DOORS";
                case CosmeticSlot.DoubleJump: return "DOUBLE JUMP";
                case CosmeticSlot.SecondLife: return "SECOND LIFE";
                default: return "OBSTACLES";
            }
        }

        static readonly string[][] names =
        {
            new[] { "NONE", "CAP", "BEANIE", "TOP HAT", "SPIKES", "MOHAWK", "CROWN", "HEADBAND", "COWBOY", "WIZARD", "VIKING" },
            new[] { "NONE", "T-SHIRT", "TANK TOP", "HOODIE", "TRENCH COAT", "CAPE", "SUIT", "STRIPES", "SCARF", "ARMOR", "JERSEY" },
            new[] { "NONE", "SHORTS", "JEANS", "TRACKSUIT", "CARGO", "KILT", "LEGGINGS", "BELL BOTTOMS", "KNEE PADS", "NINJA", "GOLD PANTS" },
            new[] { "NONE", "BOXING", "WHITE GLOVES", "CLAWS", "MITTENS", "GOALKEEPER", "ROBOT", "FINGERLESS", "WRISTBANDS", "FIRE FISTS", "ICE FISTS" },
            new[] { "NONE", "SNEAKERS", "BOOTS", "HIGH-TOPS", "ROLLER SKATES", "FLIPPERS", "ROCKET", "SPRING", "WINGED", "CLOWN", "NEON SOLES" },
            new[] { "NONE", "CYAN STREAK", "FIRE", "RAINBOW", "LIGHTNING", "GHOST", "TOXIC", "ICE", "GOLD", "NIGHT", "CANDY" },
            new[] { "CLASSIC", "HEXAGON", "SQUARE", "DIAMOND", "STAR", "TRIANGLE", "SPINNER", "HEART", "OCTAGON", "WOBBLE", "ATOM" },
            new[] { "DEFAULT", "RED BOLT", "PURPLE STORM", "GREEN ACID", "ICE BOLT", "LASER", "RAINBOW", "HAMMER", "ANVIL", "MEGA BOLT" },
            new[] { "PINK SOAP", "YELLOW BANANA", "BROWN POOP", "OIL PUDDLE", "ICE CUBE", "MARBLES", "SKATEBOARD", "GREEN SLIME", "RUBBER DUCK", "ROLLER SKATE" },
            new[] { "ICE BLOCK", "HOT DESK", "CARDBOARD BOX", "COFFIN", "CAGE", "JELLY", "BUBBLE", "SLEEPING", "STATUE", "PHONE BOOTH" },
            new[] { "DEFAULT", "PORTAL", "SMOKE", "PIXELS", "BEAM", "BLACK HOLE", "GLITCH", "CONFETTI", "LIGHTNING DASH", "RAINBOW WARP" },
            new[] { "DEFAULT" },
            new[] { "DEFAULT", "GIFT", "CHEST", "BARREL", "CRYSTAL", "EGG", "RETRO TV", "DICE", "PINATA", "UFO" },
            new[] { "DEFAULT", "RACE LIGHTS", "FIREWORKS", "RETRO", "NEON SIGN", "BOOM", "RAINBOW", "GLITCH", "BOMB", "LASER" },
            new[] { "DEFAULT", "LAVA", "ICE", "CANDY", "TOXIC", "GOLD", "CYBER", "SHADOW", "RETRO", "JUNGLE" },
            new[] { "DANCE", "WAVE", "FLEX", "THUMBS UP", "JUMP" },
            new[] { "DEFAULT", "WOODEN", "VAULT", "SLIDING", "CURTAIN", "GARAGE", "LASER", "JAIL", "ICE WALL", "BOOK" },
            new[] { "DEFAULT", "WINGS", "CLOUD", "ROCKET", "STARS", "SPRING", "BUBBLE", "LIGHTNING", "RINGS", "FEATHERS" },
            new[] { "DEFAULT", "PHOENIX", "ANGEL", "HEARTS", "PIXELS", "GRAVE", "RESPAWN BEAM", "CLONE", "REWIND", "BALLOON" },
        };

        public static string StyleName(CosmeticSlot s, int style)
        {
            var n = names[(int)s];
            if (style == n.Length) return "DARK MAGE";
            if (style == n.Length + 1) return "SPARTAN";
            return n[Mathf.Clamp(style, 0, n.Length - 1)];
        }

        static readonly Color Red = new Color(1f, 0.25f, 0.3f), Orange = new Color(1f, 0.55f, 0.15f), Yellow = new Color(1f, 0.85f, 0.25f),
            Gold = new Color(1f, 0.75f, 0.2f), White = new Color(0.92f, 0.95f, 1f), Pink = new Color(1f, 0.4f, 0.75f),
            Green = new Color(0.35f, 1f, 0.45f), Lime = new Color(0.65f, 1f, 0.2f), Blue = new Color(0.3f, 0.55f, 1f),
            DeepBlue = new Color(0.25f, 0.4f, 0.95f), Purple = new Color(0.7f, 0.4f, 1f), Silver = new Color(0.75f, 0.82f, 0.9f),
            Tan = new Color(0.9f, 0.72f, 0.45f), Brown = new Color(0.85f, 0.5f, 0.25f), Cyan = new Color(0.25f, 0.9f, 1f),
            Ice = new Color(0.6f, 0.95f, 1f), Violet = new Color(0.45f, 0.35f, 0.95f);

        static readonly Color[][] colors =
        {
            new[] { White, Red, Orange, White, Yellow, Pink, Gold, Red, Brown, Purple, Silver },
            new[] { White, Blue, Green, Silver, Tan, Red, White, Blue, Yellow, Silver, Green },
            new[] { White, Blue, DeepBlue, White, Green, Red, Pink, Purple, Orange, Violet, Gold },
            new[] { White, Red, White, Silver, Blue, Green, Yellow, Cyan, Pink, Orange, Ice },
            new[] { White, White, Brown, Red, Pink, Green, Orange, Yellow, White, Red, Lime },
            new[] { White, Cyan, Orange, Red, Yellow, White, Lime, Ice, Gold, Purple, Pink },
            new[] { new Color(0.5f, 0.9f, 1f), Green, White, Pink, Gold, Orange, Cyan, Red, Red, Purple, Yellow },
            new[] { Yellow, Red, Purple, Lime, Ice, Pink, Orange, Gold, Silver, White },
            new[] { new Color(1f, 0.55f, 0.85f), Yellow, Brown, Purple, Ice, Cyan, Orange, Green, Yellow, Pink },
            new[] { Ice, Cyan, Tan, Brown, Silver, Green, Ice, Purple, Gold, Red },
            new[] { new Color(1f, 0.4f, 0.9f), Blue, Silver, Lime, Green, Purple, Red, Pink, Yellow, Orange },
            new[] { new Color(0.6f, 0.62f, 0.75f) },
            new[] { new Color(0.95f, 0.55f, 1f), Red, Gold, Brown, Cyan, Pink, Orange, White, Orange, Lime },
            new[] { new Color(0.13f, 0.9f, 1f), Green, Pink, Yellow, Purple, Orange, Red, Lime, Red, Cyan },
            new[] { new Color(0.45f, 0.35f, 1f), Orange, Ice, Pink, Lime, Gold, Blue, Purple, Pink, Green },
            new[] { Cyan, Yellow, Orange, Green, Pink },
            new[] { new Color(0.4f, 1f, 0.45f), Brown, Silver, Cyan, Red, Orange, Red, Silver, Ice, Purple },
            new[] { Cyan, White, White, Orange, Yellow, Lime, Ice, Yellow, Cyan, White },
            new[] { Yellow, Orange, Gold, Pink, Lime, Silver, Cyan, Blue, Purple, Red },
        };

        /// <summary>The main colour of a style (shown in the menu and used to draw it).</summary>
        public static Color ColorOf(CosmeticSlot s, int style)
        {
            if (IsDarkMage(s, style)) return DarkLight;
            if (IsSpartan(s, style)) return SpartaGold;
            var c = colors[(int)s];
            return c[Mathf.Clamp(style, 0, c.Length - 1)];
        }

        // ---------- your own outfit ----------

        static bool loaded;
        static Look mine;

        /// <summary>The outfit you picked (saved on this device).</summary>
        public static Look Mine
        {
            get
            {
                if (!loaded)
                {
                    loaded = true;
                    long code, code2;
                    mine = new Look(long.TryParse(PlayerPrefs.GetString(SaveKey, "0"), out code) ? code : 0,
                                    long.TryParse(PlayerPrefs.GetString(SaveKey2, "0"), out code2) ? code2 : 0);
                }
                return mine;
            }
        }

        public static void SetMine(CosmeticSlot slot, int style)
        {
            var l = Mine;
            l[slot] = style;
            mine = l;
            Save(l);
        }

        /// <summary>A random outfit (bots): most slots get something, some stay plain.</summary>
        public static Look Random(System.Random rnd)
        {
            var l = new Look(0, 0);
            for (int i = 0; i < Slots; i++)
            {
                var slot = (CosmeticSlot)i;
                int n = names[i].Length;   // never DARK MAGE: bots don't get the secret set
                l[slot] = n > 1 && rnd.NextDouble() < 0.8 ? rnd.Next(1, n) : 0;
            }
            return l;
        }
    }

    /// <summary>
    /// Polylines to draw, collected by OutfitShapes and turned into LineRenderers (in the world) or a UI mesh
    /// (player cards). Reused every frame, so no garbage.
    /// </summary>
    public class StrokeList
    {
        public struct Stroke
        {
            public int start, count;
            public Color color;
            public float width;
            public bool loop;
            public int layer;   // -1 behind the body, 0 on it, 1 in front
        }

        public readonly List<Vector2> points = new List<Vector2>(256);
        public readonly List<Stroke> strokes = new List<Stroke>(32);
        Stroke open;

        public void Clear() { points.Clear(); strokes.Clear(); }

        public void Begin(Color color, float width, int layer = 0, bool loop = false)
        {
            open = new Stroke { start = points.Count, color = color, width = width, layer = layer, loop = loop };
        }

        public void Add(Vector2 p) { points.Add(p); }

        public void End()
        {
            open.count = points.Count - open.start;
            if (open.count >= 2) strokes.Add(open);
            else points.RemoveRange(open.start, open.count);
        }
    }
}
