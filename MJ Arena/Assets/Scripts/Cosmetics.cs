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

        /// <summary>Standing still, as in the room's player cards.</summary>
        public static StickPose Standing()
        {
            var p = new StickPose();
            p.hip = new Vector2(0f, StickmanVisual.HipY);
            p.neck = new Vector2(0f, StickmanVisual.NeckY);
            p.shoulder = Vector2.Lerp(p.hip, p.neck, 0.9f);
            p.head = p.neck + new Vector2(0f, StickmanVisual.HeadR + 0.03f);
            Limb(p.hip, 0.12f, StickmanVisual.Thigh, 0.12f, StickmanVisual.Shin, out p.kneeF, out p.footF);
            Limb(p.hip, -0.12f, StickmanVisual.Thigh, -0.12f, StickmanVisual.Shin, out p.kneeB, out p.footB);
            Limb(p.shoulder, 0.25f, StickmanVisual.UpperArm, 0.45f, StickmanVisual.Forearm, out p.elbowF, out p.handF);
            Limb(p.shoulder, -0.25f, StickmanVisual.UpperArm, -0.05f, StickmanVisual.Forearm, out p.elbowB, out p.handB);
            return p;
        }
    }

    /// <summary>What can be styled: the stickman (CHARACTER tab) and the box effects (EFFECTS tab).</summary>
    public enum CosmeticSlot { Head, Top, Pants, Gloves, Shoes, Trail, Shield, Lightning, Soap, Freeze, Teleport }

    /// <summary>
    /// A whole outfit: one style (0 = none / classic) per slot, packed 4 bits per slot into one long,
    /// so it travels over the network as a single field.
    /// </summary>
    public struct Look
    {
        public long code;
        public Look(long code) { this.code = code; }

        public int this[CosmeticSlot slot]
        {
            get { return (int)((code >> ((int)slot * 4)) & 0xF); }
            set
            {
                int shift = (int)slot * 4;
                long v = Mathf.Clamp(value, 0, Cosmetics.StyleCount(slot) - 1) & 0xF;
                code = (code & ~(0xFL << shift)) | (v << shift);
            }
        }

        public static readonly Look Classic = new Look(0);
    }

    /// <summary>All the styles: names, colours, your saved outfit, random outfits for bots.</summary>
    public static class Cosmetics
    {
        public const int Slots = 11;
        /// <summary>Styles per CHARACTER slot and the shield (besides 0 = none / classic).</summary>
        public const int Styles = 10;
        const string SaveKey = "MJArena.Look2";

        /// <summary>The CHARACTER tab, then the EFFECTS tab.</summary>
        public static readonly CosmeticSlot[] CharacterSlots = { CosmeticSlot.Head, CosmeticSlot.Top, CosmeticSlot.Pants, CosmeticSlot.Gloves, CosmeticSlot.Shoes, CosmeticSlot.Trail };
        public static readonly CosmeticSlot[] EffectSlots = { CosmeticSlot.Shield, CosmeticSlot.Lightning, CosmeticSlot.Soap, CosmeticSlot.Freeze, CosmeticSlot.Teleport };

        /// <summary>How many choices a slot has, the default / none included.</summary>
        public static int StyleCount(CosmeticSlot s) { return names[(int)s].Length; }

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
                default: return "TELEPORT";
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
        };

        public static string StyleName(CosmeticSlot s, int style) { var n = names[(int)s]; return n[Mathf.Clamp(style, 0, n.Length - 1)]; }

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
        };

        /// <summary>The main colour of a style (shown in the menu and used to draw it).</summary>
        public static Color ColorOf(CosmeticSlot s, int style) { var c = colors[(int)s]; return c[Mathf.Clamp(style, 0, c.Length - 1)]; }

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
                    long code;
                    mine = new Look(long.TryParse(PlayerPrefs.GetString(SaveKey, "0"), out code) ? code : 0);
                }
                return mine;
            }
        }

        public static void SetMine(CosmeticSlot slot, int style)
        {
            var l = Mine;
            l[slot] = style;
            mine = l;
            PlayerPrefs.SetString(SaveKey, l.code.ToString());
            PlayerPrefs.Save();
        }

        /// <summary>A random outfit (bots): most slots get something, some stay plain.</summary>
        public static Look Random(System.Random rnd)
        {
            var l = new Look(0);
            for (int i = 0; i < Slots; i++)
            {
                var slot = (CosmeticSlot)i;
                int n = StyleCount(slot);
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
