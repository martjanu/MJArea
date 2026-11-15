using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// SPARTA (the hot gates, docs/design/SPARTA_MAP_SPEC.md): its colours and the drawing helpers shared by the track pieces, the
    /// decor and the finish (bronze and blood-red, dust and embers - less neon than the other maps).
    /// </summary>
    public static class SpartaLook
    {
        static Color Hex(string h) { Color c; ColorUtility.TryParseHtmlString(h, out c); return c; }

        public static readonly Color SkyTop = Hex("#120D14"), Dusk = Hex("#7A3B1E"), DuskLow = Hex("#3A1A16"),
            Cliffs = Hex("#24171A"), Sea = Hex("#1B2433"), SeaHigh = Hex("#4A5A70"),
            Road = Hex("#3B2E25"), RoadEdge = Hex("#8A6A48"),
            Bronze = Hex("#C08A4A"), BronzeGlow = Hex("#E0A85E"), Crimson = Hex("#9E2433"),
            Hazard = Hex("#FF4A3D"), HazardEdge = Hex("#FFB08A"), Tell = Hex("#FFD27A"), Ember = Hex("#FF8A3D"),
            Dark = Hex("#0E0A0C"), Body = Hex("#2A1E18"), Stone = Hex("#5A4636"), Gold = Hex("#FFC85A"), Lambda = Hex("#B3263A");

        /// <summary>The music's tempo: 128 BPM. The phalanx steps every 2 beats; hedges and vents run on beats too.</summary>
        public const float Beat = 60f / 128f, Step = Beat * 2f;

        /// <summary>A circle's points (for shields, helmets, rings).</summary>
        public static Vector3[] Circle(Vector2 c, float r, int n = 14)
        {
            var p = new Vector3[n];
            for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2f / n; p[i] = new Vector3(c.x + Mathf.Cos(a) * r, c.y + Mathf.Sin(a) * r, 0f); }
            return p;
        }

        /// <summary>A round hoplite shield (aspis) facing you: a bronze rim, a dark face and a red lambda.</summary>
        public static void Shield(Transform parent, Vector2 c, float r, float glow, int order)
        {
            NeonDraw.Line(parent, "Rim", NeonDraw.Hdr(Bronze, glow), 0.07f, true, Circle(c, r), order + 1);
            NeonDraw.Line(parent, "Lambda", NeonDraw.Hdr(Lambda, 1.3f), 0.06f, false, new[]
            {
                new Vector3(c.x - r * 0.45f, c.y - r * 0.5f), new Vector3(c.x, c.y + r * 0.55f), new Vector3(c.x + r * 0.45f, c.y - r * 0.5f),
            }, order + 1);
        }

        /// <summary>A hoplite seen from the side: legs, a dark body, a Corinthian helmet with a crimson crest.</summary>
        public static void Hoplite(Transform parent, Vector2 feet, float h, int order, bool spearUp = true)
        {
            Color body = NeonDraw.Hdr(Bronze, 0.55f), crest = NeonDraw.Hdr(Crimson, 1.1f);
            float hip = feet.y + h * 0.45f, neck = feet.y + h * 0.8f, head = feet.y + h * 0.9f;
            NeonDraw.Line(parent, "Legs", body, 0.06f, false, new[] { new Vector3(feet.x - 0.15f, feet.y), new Vector3(feet.x, hip), new Vector3(feet.x + 0.15f, feet.y) }, order);
            NeonDraw.Line(parent, "Torso", body, 0.08f, false, new[] { new Vector3(feet.x, hip), new Vector3(feet.x, neck) }, order);
            NeonDraw.Line(parent, "Helm", NeonDraw.Hdr(Bronze, 0.9f), 0.06f, true, Circle(new Vector2(feet.x, head), h * 0.08f, 8), order);
            NeonDraw.Line(parent, "Crest", crest, 0.07f, false, new[]
            {
                new Vector3(feet.x - h * 0.1f, head + h * 0.06f), new Vector3(feet.x, head + h * 0.13f), new Vector3(feet.x + h * 0.1f, head + h * 0.07f),
            }, order);
            if (spearUp)
                NeonDraw.Line(parent, "Spear", NeonDraw.Hdr(Stone, 0.9f), 0.04f, false, new[] { new Vector3(feet.x + 0.25f, feet.y + 0.2f), new Vector3(feet.x + 0.25f, feet.y + h * 1.35f) }, order);
        }

        // ---------- Greek capitals as strokes (ΘΕΡΜΟΠΥΛΑΙ, ΜΟΛΩΝ ΛΑΒΕ): the fonts have no Greek ----------

        static readonly Dictionary<char, Vector2[][]> glyphs = new Dictionary<char, Vector2[][]>
        {
            { 'Θ', new[] { Ring(0.5f, 0.5f, 0.42f, 0.5f), new[] { V(0.25f, 0.5f), V(0.75f, 0.5f) } } },
            { 'Ε', new[] { new[] { V(0.8f, 1f), V(0.15f, 1f), V(0.15f, 0f), V(0.8f, 0f) }, new[] { V(0.15f, 0.5f), V(0.65f, 0.5f) } } },
            { 'Ρ', new[] { new[] { V(0.15f, 0f), V(0.15f, 1f), V(0.7f, 1f), V(0.85f, 0.85f), V(0.85f, 0.65f), V(0.7f, 0.5f), V(0.15f, 0.5f) } } },
            { 'Μ', new[] { new[] { V(0.1f, 0f), V(0.1f, 1f), V(0.5f, 0.45f), V(0.9f, 1f), V(0.9f, 0f) } } },
            { 'Ο', new[] { Ring(0.5f, 0.5f, 0.42f, 0.5f) } },
            { 'Π', new[] { new[] { V(0.15f, 0f), V(0.15f, 1f), V(0.85f, 1f), V(0.85f, 0f) } } },
            { 'Υ', new[] { new[] { V(0.1f, 1f), V(0.5f, 0.5f), V(0.9f, 1f) }, new[] { V(0.5f, 0.5f), V(0.5f, 0f) } } },
            { 'Λ', new[] { new[] { V(0.1f, 0f), V(0.5f, 1f), V(0.9f, 0f) } } },
            { 'Α', new[] { new[] { V(0.1f, 0f), V(0.5f, 1f), V(0.9f, 0f) }, new[] { V(0.28f, 0.4f), V(0.72f, 0.4f) } } },
            { 'Ι', new[] { new[] { V(0.5f, 0f), V(0.5f, 1f) } } },
            { 'Ω', new[] { new[] { V(0.1f, 0f), V(0.35f, 0f), V(0.15f, 0.35f), V(0.2f, 0.8f), V(0.5f, 1f), V(0.8f, 0.8f), V(0.85f, 0.35f), V(0.65f, 0f), V(0.9f, 0f) } } },
            { 'Ν', new[] { new[] { V(0.15f, 0f), V(0.15f, 1f), V(0.85f, 0f), V(0.85f, 1f) } } },
            { 'Β', new[] { new[] { V(0.15f, 0f), V(0.15f, 1f), V(0.65f, 1f), V(0.8f, 0.87f), V(0.8f, 0.63f), V(0.65f, 0.52f), V(0.15f, 0.52f), V(0.72f, 0.52f), V(0.88f, 0.38f), V(0.88f, 0.14f), V(0.72f, 0f), V(0.15f, 0f) } } },
        };

        static Vector2 V(float x, float y) { return new Vector2(x, y); }
        static Vector2[] Ring(float cx, float cy, float rx, float ry)
        {
            var p = new Vector2[13];
            for (int i = 0; i < 13; i++) { float a = i * Mathf.PI * 2f / 12f; p[i] = new Vector2(cx + Mathf.Cos(a) * rx, cy + Mathf.Sin(a) * ry); }
            return p;
        }

        /// <summary>Writes Greek capitals as glowing strokes, the text centred on `centre` (letters `h` tall).</summary>
        public static void Greek(Transform parent, string text, Vector2 centre, float h, Color c, int order)
        {
            float w = h * 0.75f, gap = h * 0.25f;
            float total = text.Length * (w + gap) - gap, x = centre.x - total * 0.5f, y = centre.y - h * 0.5f;
            foreach (char ch in text)
            {
                Vector2[][] strokes;
                if (glyphs.TryGetValue(ch, out strokes))
                    foreach (var s in strokes)
                    {
                        var p = new Vector3[s.Length];
                        for (int i = 0; i < s.Length; i++) p[i] = new Vector3(x + s[i].x * w, y + s[i].y * h, 0f);
                        NeonDraw.Line(parent, "Letter", c, h * 0.09f, false, p, order);
                    }
                x += w + gap;
            }
        }
    }
}
