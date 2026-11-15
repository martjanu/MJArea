using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    /// <summary>How rare a style is (BACKLOG 4, docs/design/RARITY_PLAN.md - approved 2026-11-05). UNIQUE = the secret sets.</summary>
    public enum Rarity { Common, Rare, Epic, Legendary, Mythic, Unique }

    /// <summary>
    /// Every style's rarity, by name (docs/design/RARITY_PLAN.md): in a full slot 3 COMMON, 3 RARE, 2 EPIC, 1 LEGENDARY, 1 MYTHIC.
    /// The first style of a slot (NONE / CLASSIC / DEFAULT...) and anything not listed is COMMON; DARK MAGE and
    /// SPARTAN are UNIQUE. Locks, the shop and reward boxes (BACKLOG 3 / 14) will use these tiers.
    /// </summary>
    public static class Rarities
    {
        // slot -> style name -> tier (only the non-COMMON ones)
        static readonly Dictionary<CosmeticSlot, Dictionary<string, Rarity>> table = Build();

        static Dictionary<CosmeticSlot, Dictionary<string, Rarity>> Build()
        {
            var t = new Dictionary<CosmeticSlot, Dictionary<string, Rarity>>();
            Add(t, CosmeticSlot.Head, "COWBOY,SPIKES,TOP HAT", "MOHAWK,VIKING", "WIZARD", "CROWN");
            Add(t, CosmeticSlot.Top, "HOODIE,JERSEY,SCARF", "TRENCH COAT,SUIT", "ARMOR", "CAPE");
            Add(t, CosmeticSlot.Pants, "CARGO,LEGGINGS,KNEE PADS", "KILT,BELL BOTTOMS", "NINJA", "GOLD PANTS");
            Add(t, CosmeticSlot.Gloves, "BOXING,WHITE GLOVES,GOALKEEPER", "CLAWS,ROBOT", "ICE FISTS", "FIRE FISTS");
            Add(t, CosmeticSlot.Shoes, "FLIPPERS,CLOWN,NEON SOLES", "ROLLER SKATES,SPRING", "WINGED", "ROCKET");
            Add(t, CosmeticSlot.Trail, "TOXIC,ICE,GHOST", "FIRE,LIGHTNING", "GOLD", "RAINBOW");
            Add(t, CosmeticSlot.Shield, "DIAMOND,TRIANGLE,HEART", "STAR,WOBBLE", "SPINNER", "ATOM");
            Add(t, CosmeticSlot.Lightning, "PURPLE STORM,ICE BOLT,LASER", "HAMMER,ANVIL", "MEGA BOLT", "RAINBOW");
            Add(t, CosmeticSlot.Soap, "BROWN POOP,ICE CUBE,MARBLES", "SKATEBOARD,GREEN SLIME", "ROLLER SKATE", "RUBBER DUCK");
            Add(t, CosmeticSlot.Freeze, "JELLY,BUBBLE,SLEEPING", "HOT DESK,PHONE BOOTH", "STATUE", "COFFIN");
            Add(t, CosmeticSlot.Teleport, "PORTAL,BEAM,CONFETTI", "GLITCH,LIGHTNING DASH", "BLACK HOLE", "RAINBOW WARP");
            Add(t, CosmeticSlot.Boxes, "CHEST,DICE,EGG", "RETRO TV,PINATA", "CRYSTAL", "UFO");
            Add(t, CosmeticSlot.Go, "NEON SIGN,BOOM,BOMB", "FIREWORKS,GLITCH", "LASER", "RAINBOW");
            Add(t, CosmeticSlot.Obstacles, "CANDY,TOXIC,RETRO", "LAVA,SHADOW", "CYBER", "GOLD");
            Add(t, CosmeticSlot.Ready, "FLEX", "JUMP", "", "");
            Add(t, CosmeticSlot.Doors, "GARAGE,CURTAIN,JAIL", "VAULT,ICE WALL", "BOOK", "LASER");
            Add(t, CosmeticSlot.DoubleJump, "STARS,BUBBLE,FEATHERS", "RINGS,LIGHTNING", "ROCKET", "WINGS");
            Add(t, CosmeticSlot.SecondLife, "PIXELS,GRAVE,CLONE", "RESPAWN BEAM,REWIND", "ANGEL", "PHOENIX");
            return t;
        }

        static void Add(Dictionary<CosmeticSlot, Dictionary<string, Rarity>> t, CosmeticSlot slot, string rare, string epic, string legendary, string mythic)
        {
            var d = new Dictionary<string, Rarity>();
            Put(d, rare, Rarity.Rare); Put(d, epic, Rarity.Epic); Put(d, legendary, Rarity.Legendary); Put(d, mythic, Rarity.Mythic);
            t[slot] = d;
        }

        static void Put(Dictionary<string, Rarity> d, string names, Rarity r)
        {
            foreach (var n in names.Split(',')) if (n.Length > 0) d[n] = r;
        }

        /// <summary>The rarity of this slot's style.</summary>
        public static Rarity Of(CosmeticSlot slot, int style)
        {
            if (Cosmetics.IsDarkMage(slot, style) || Cosmetics.IsSpartan(slot, style)) return Rarity.Unique;
            Dictionary<string, Rarity> d;
            Rarity r;
            if (style > 0 && table.TryGetValue(slot, out d) && d.TryGetValue(Cosmetics.StyleName(slot, style), out r)) return r;
            return Rarity.Common;
        }

        public static string Name(Rarity r) { return r.ToString().ToUpperInvariant(); }

        static readonly Color[] colors =
        {
            new Color(0.66f, 0.7f, 0.78f),   // COMMON grey
            new Color(0.3f, 0.62f, 1f),      // RARE blue
            new Color(0.72f, 0.42f, 1f),     // EPIC violet
            new Color(1f, 0.78f, 0.22f),     // LEGENDARY gold
            new Color(1f, 0.3f, 0.7f),       // MYTHIC pink
        };

        // UNIQUE: fades through seven colours, two seconds each
        static readonly Color[] uniqueCycle =
        {
            new Color(1f, 0.3f, 0.35f), new Color(1f, 0.6f, 0.2f), new Color(1f, 0.92f, 0.3f), new Color(0.35f, 1f, 0.5f),
            new Color(0.25f, 0.9f, 1f), new Color(0.4f, 0.5f, 1f), new Color(0.85f, 0.4f, 1f),
        };

        /// <summary>The tier's colour; UNIQUE changes with time (call it every frame to animate).</summary>
        public static Color ColorOf(Rarity r, float time)
        {
            if (r != Rarity.Unique) return colors[(int)r];
            float u = Mathf.Repeat(time / 2f, uniqueCycle.Length);
            int i = Mathf.FloorToInt(u);
            return Color.Lerp(uniqueCycle[i], uniqueCycle[(i + 1) % uniqueCycle.Length], Mathf.SmoothStep(0f, 1f, u - i));
        }
    }
}
