using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// The maps (docs/design/MAP_PLAN.md, docs/design/CASTLE_2500_PLAN.md). Sprint: NEON DASH (the classic sprint) or DARK MAGE CASTLE (only
    /// the look changes). Full 2.5 km: NEON GAUNTLET or the DARK MAGE CASTLE 2.5 km - a track of its own, with floors,
    /// branching paths and castle obstacles (LevelGenerator.Castle.cs). A castle map has the same id in both lists, so a
    /// castle match's tie-break sprint runs in the castle too.
    /// </summary>
    public static class Maps
    {
        public const int NeonDash = 0, DarkMageCastle = 1, SpartaSprint = 2;
        /// <summary>GALAXY RUN's own map (the 10 km hoverboard mode, developer 2026-12-01): only that mode uses it, and
        /// that mode uses only it. It sits after the sprint maps but is never in the sprint pick lists.</summary>
        public const int Galaxy = 3;
        const int SprintPickable = 3;
        public const int NeonGauntlet = 0, CastleFull = 1, SpartaFull = 2;

        static readonly string[] SprintNames = { "NEON DASH", "DARK MAGE CASTLE", "SPARTA", "GALAXY" };
        // (SPARTA is a sprint map only - developer 2026-11-14; its 2.5 km code, `SpartaFull`, stays but can't be picked)
        static readonly string[] FullNames = { "NEON GAUNTLET", "DARK MAGE CASTLE" };

        /// <summary>Maps only PRACTICE may use (none now: the SPARTA sprint opened to bot matches, rooms, QUICK PLAY and RANKED on
        /// 2026-11-28, developer: "Sparta galimas tik 1 km bėgimo mode tiek bot match tiek multiplayer"). Kept for the next new map.</summary>
        public static bool PracticeOnly(bool sprint, int map) { return false; }
        /// <summary>The maps rooms / bot matches may use (the practice-only ones are last in the lists).</summary>
        public static int OnlineCount(bool sprint)
        {
            int n = Count(sprint);
            while (n > 1 && PracticeOnly(sprint, n - 1)) n--;
            return n;
        }
        /// <summary>Your pick for a room / bot match: a practice-only pick falls back to the first map.</summary>
        public static int OnlineChoice(bool sprint) { int m = Choice(sprint); return PracticeOnly(sprint, m) && !PracticeOnlyEverywhere ? 0 : m; }
        /// <summary>Test switch (BotSim on SPARTA): the practice-only maps work in a bot match too.</summary>
        public static bool PracticeOnlyEverywhere;

        public static int Count(bool sprint) { return sprint ? SprintPickable : FullNames.Length; }
        public static string Name(bool sprint, int map)
        {
            var n = sprint ? SprintNames : FullNames;
            return n[Mathf.Clamp(map, 0, n.Length - 1)];
        }

        const string SprintChoiceKey = "MJArena.SprintMap";
        /// <summary>The sprint map you picked (rooms you create, bot matches, practice). Saved on the device.</summary>
        public static int SprintChoice
        {
            get { return Mathf.Clamp(PlayerPrefs.GetInt(SprintChoiceKey, NeonDash), 0, SprintPickable - 1); }
            set { PlayerPrefs.SetInt(SprintChoiceKey, Mathf.Clamp(value, 0, SprintPickable - 1)); PlayerPrefs.Save(); }
        }

        /// <summary>A sprint map was ever picked (until then the menus say CHOOSE MAP; NEON DASH is used).</summary>
        public static bool SprintChosen { get { return PlayerPrefs.HasKey(SprintChoiceKey); } }

        const string FullChoiceKey = "MJArena.FullMap";
        /// <summary>The full-track map you picked. Saved on the device.</summary>
        public static int FullChoice
        {
            get { return Mathf.Clamp(PlayerPrefs.GetInt(FullChoiceKey, NeonGauntlet), 0, FullNames.Length - 1); }
            set { PlayerPrefs.SetInt(FullChoiceKey, Mathf.Clamp(value, 0, FullNames.Length - 1)); PlayerPrefs.Save(); }
        }

        /// <summary>The map you picked for this mode.</summary>
        public static int Choice(bool sprint) { return sprint ? SprintChoice : FullChoice; }
        public static void SetChoice(bool sprint, int map) { if (sprint) SprintChoice = map; else FullChoice = map; }

        /// <summary>The map of the track being run right now (set by LevelGenerator.ResetTrack).</summary>
        public static int Active { get; set; }
        public static bool ActiveSprint { get; set; }
        /// <summary>A castle track (the sprint hall or the full castle): castle music.</summary>
        public static bool CastleActive { get { return Active == DarkMageCastle; } }
        /// <summary>The castle sprint: one long hall (CastleDecor).</summary>
        public static bool CastleSprintActive { get { return ActiveSprint && Active == DarkMageCastle; } }
        /// <summary>The DARK MAGE CASTLE 2.5 km: floors and branching paths (LevelGenerator.Castle.cs).</summary>
        public static bool CastleFullActive { get { return !ActiveSprint && Active == CastleFull; } }
        /// <summary>GALAXY RUN's space: hoverboards, no ground, planets going by (GalaxyDecor).</summary>
        public static bool GalaxyActive { get { return ActiveSprint && Active == Galaxy; } }
        /// <summary>SPARTA (the hot gates), sprint or 2.5 km: its look and music.</summary>
        public static bool SpartaActive { get { return Active == SpartaSprint; } }
        /// <summary>SPARTA 2.5 km: the shield road and the pass (LevelGenerator.Sparta.cs).</summary>
        public static bool SpartaFullActive { get { return !ActiveSprint && Active == SpartaFull; } }
    }

    /// <summary>
    /// DARK MAGE CASTLE: the sprint run through castle halls. Purely decoration, built in 20 m pieces around the
    /// camera (and dropped behind it): a brick floor, a dim back wall with stone columns, torches burning dark-blue,
    /// Gothic windows with the moon and stars, Dark Mage banners, and a ceiling that rises and dips (always far
    /// above any jump) with chandeliers swaying on chains. No colliders: nothing here can be touched.
    /// </summary>
    public class CastleDecor : MonoBehaviour
    {
        const float Piece = 20f;
        /// <summary>The ceiling never comes lower than this above the floor (a full jump reaches ~3.5 m).</summary>
        const float CeilingMin = 6.6f;
        LevelGenerator level;
        readonly Dictionary<int, GameObject> built = new Dictionary<int, GameObject>();

        static readonly Color Stone = new Color(0.25f, 0.3f, 0.7f), Edge = new Color(0.45f, 0.78f, 1f),
            Violet = new Color(0.45f, 0.3f, 0.95f), Wall = new Color(0.035f, 0.04f, 0.1f, 1f);

        public static CastleDecor For(LevelGenerator lv)
        {
            var d = lv.GetComponent<CastleDecor>();
            if (d == null) { d = lv.gameObject.AddComponent<CastleDecor>(); d.level = lv; }
            return d;
        }

        /// <summary>Show the castle (a castle sprint, or `tall`: the castle 2.5 km with its floors) or clear it away.</summary>
        public void Set(bool on, bool tall = false)
        {
            foreach (var kv in built) if (kv.Value != null) Destroy(kv.Value);
            built.Clear();
            enabled = on;
            this.tall = tall;
        }
        bool tall;

        float Floor { get { return level.baseGroundY; } }

        /// <summary>The ceiling's height above the floor at x: slow rises and dips, never below CeilingMin.</summary>
        static float Ceiling(float x)
        {
            return CeilingMin + 1.1f + Mathf.Sin(x * 0.045f) * 0.8f + Mathf.Sin(x * 0.11f + 1.3f) * 0.3f;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null || level == null) return;
            float half = cam.orthographicSize * cam.aspect;
            int from = Mathf.FloorToInt((cam.transform.position.x - half - 4f) / Piece);
            int to = Mathf.FloorToInt((cam.transform.position.x + half + 4f) / Piece);
            for (int i = from; i <= to; i++) if (!built.ContainsKey(i)) built[i] = Build(i);
            // drop the pieces well out of view
            List<int> gone = null;
            foreach (var kv in built)
                if (kv.Key < from - 1 || kv.Key > to + 1) { if (gone == null) gone = new List<int>(); gone.Add(kv.Key); }
            if (gone != null) foreach (var k in gone) { if (built[k] != null) Destroy(built[k]); built.Remove(k); }
        }

        GameObject Build(int index)
        {
            if (tall) return BuildTall(index);
            var go = new GameObject("Castle" + index);
            go.transform.SetParent(transform, false);
            float x0 = index * Piece, y = Floor;
            go.transform.position = new Vector3(x0, y, 0f);
            var t = go.transform;
            var rnd = new System.Random(index * 7919 + 17);   // the same hall on every machine
            System.Func<Color, float, float, Color> H = (c, g, a) => NeonDraw.Hdr(c, g, a);

            // the dim back wall up to the ceiling, and the dark above the ceiling line
            NeonDraw.Fill(t, "Wall", new Vector2(Piece * 0.5f, 5f), new Vector2(Piece + 0.05f, 10f), Wall, -30);

            // brick floor: courses all the way down below the floor line (no empty space under the run), the joints
            // offset course to course, fading a little with depth
            for (int row = 0; row < 16; row++)
            {
                float top = -0.05f - row * 0.5f, bottom = top - 0.5f;
                var pts = new List<Vector3>();
                float off = row % 2 == 0 ? 0f : 0.5f;
                for (float x = -off; x <= Piece + 0.01f; x += 1f)
                {
                    float xa = Mathf.Max(0f, x), xb = Mathf.Min(Piece, x + 1f);
                    pts.Add(new Vector3(xa, top)); pts.Add(new Vector3(xa, bottom)); pts.Add(new Vector3(xb, bottom)); pts.Add(new Vector3(xb, top));
                }
                NeonDraw.Line(t, "Bricks", H(Stone, Mathf.Lerp(1.1f, 0.55f, row / 15f), 0.8f), 0.04f, false, pts.ToArray(), 2);   // over the ground fill
            }

            // the ceiling line and the dark vault above it
            var ceil = new Vector3[21];
            for (int i = 0; i < ceil.Length; i++) { float lx = i * Piece / 20f; ceil[i] = new Vector3(lx, Ceiling(x0 + lx)); }
            NeonDraw.Line(t, "Ceiling", H(Edge, 1.2f, 0.9f), 0.07f, false, ceil, -6);
            NeonDraw.Fill(t, "Vault", new Vector2(Piece * 0.5f, CeilingMin + 1.1f + 1.2f + 6f), new Vector2(Piece + 0.05f, 12f), new Color(0.015f, 0.015f, 0.05f, 1f), -7);
            // the vault is brick too: courses that follow the ceiling's rise and dip, fading upwards like the floor's
            for (int row = 0; row < 14; row++)
            {
                float lo = 0.05f + row * 0.5f, hi = lo + 0.5f;
                var pts = new List<Vector3>();
                float off = row % 2 == 0 ? 0f : 0.5f;
                for (float x = -off; x <= Piece + 0.01f; x += 1f)
                {
                    float xa = Mathf.Max(0f, x), xb = Mathf.Min(Piece, x + 1f);
                    float ca = Ceiling(x0 + xa), cb = Ceiling(x0 + xb);
                    pts.Add(new Vector3(xa, ca + lo)); pts.Add(new Vector3(xa, ca + hi)); pts.Add(new Vector3(xb, cb + hi)); pts.Add(new Vector3(xb, cb + lo));
                }
                NeonDraw.Line(t, "VaultBricks", H(Stone, Mathf.Lerp(1.1f, 0.55f, row / 13f), 0.8f), 0.04f, false, pts.ToArray(), -6);
            }

            // two stone columns per piece, a torch on each
            for (int k = 0; k < 2; k++)
            {
                float cx = 2f + k * 10f, ch = Ceiling(x0 + cx);
                NeonDraw.Line(t, "Column", H(Stone, 0.9f, 0.7f), 0.06f, false, new[] { new Vector3(cx - 0.35f, 0f), new Vector3(cx - 0.35f, ch) }, -12);
                NeonDraw.Line(t, "Column", H(Stone, 0.9f, 0.7f), 0.06f, false, new[] { new Vector3(cx + 0.35f, 0f), new Vector3(cx + 0.35f, ch) }, -12);
                NeonDraw.Line(t, "Capital", H(Stone, 1f, 0.8f), 0.06f, false, new[] { new Vector3(cx - 0.55f, ch - 0.3f), new Vector3(cx + 0.55f, ch - 0.3f) }, -12);
                NeonDraw.Line(t, "Base", H(Stone, 1f, 0.8f), 0.06f, false, new[] { new Vector3(cx - 0.55f, 0.25f), new Vector3(cx + 0.55f, 0.25f) }, -12);
                // the torch: a bracket and dark-blue flames
                NeonDraw.Line(t, "Bracket", H(Edge, 1.2f, 0.8f), 0.05f, false, new[] { new Vector3(cx + 0.35f, 3.1f), new Vector3(cx + 0.6f, 3.3f), new Vector3(cx + 0.6f, 3.6f) }, -11);
                var fire = Particles.DarkFlames(t, new Vector3(cx + 0.6f, 3.75f, 0f), 10f, new Vector3(0.12f, 0.08f, 0.01f), 0.9f, 0.32f, -10);
                var fm = fire.main;
                fm.startColor = new ParticleSystem.MinMaxGradient(Edge, new Color(0.35f, 0.4f, 1f));
            }

            // a Gothic window with the moon and stars between the columns
            {
                float wx = 7f, wy = 2.4f, ww = 1.6f, wh = 2.6f;
                var arch = new List<Vector3> { new Vector3(wx - ww * 0.5f, wy), new Vector3(wx - ww * 0.5f, wy + wh) };
                for (int i = 0; i <= 8; i++)
                {
                    float a = Mathf.PI * i / 8f;   // a pointed arch: two arcs meeting at the top
                    float r = ww * 0.5f;
                    pts2(arch, wx, wy + wh, r, a);
                }
                arch.Add(new Vector3(wx + ww * 0.5f, wy));
                NeonDraw.Fill(t, "Glass", new Vector2(wx, wy + wh * 0.6f), new Vector2(ww, wh * 1.2f), new Color(0.06f, 0.08f, 0.2f, 1f), -14);
                NeonDraw.Line(t, "Window", H(Edge, 1.1f, 0.85f), 0.06f, true, arch.ToArray(), -12);
                NeonDraw.Line(t, "Mullion", H(Edge, 0.8f, 0.6f), 0.03f, false, new[] { new Vector3(wx, wy), new Vector3(wx, wy + wh + 0.5f) }, -12);
                NeonDraw.Line(t, "Moon", H(new Color(0.85f, 0.9f, 1f), 1.4f, 0.9f), 0.05f, true, NeonDraw.CirclePoints(new Vector2(wx + 0.35f, wy + wh * 0.75f), 0.22f, 14), -13);
                for (int s = 0; s < 4; s++)
                {
                    float sx = wx - 0.55f + (float)rnd.NextDouble() * 1.1f, sy = wy + 0.4f + (float)rnd.NextDouble() * (wh - 0.6f);
                    NeonDraw.Line(t, "Star", H(Color.white, 1.4f, 0.8f), 0.04f, false, new[] { new Vector3(sx - 0.05f, sy), new Vector3(sx + 0.05f, sy) }, -13);
                }
            }

            // a Dark Mage banner hanging from the ceiling, and a chandelier swaying on its chain
            {
                float bx = 12.5f + (float)rnd.NextDouble() * 2f, top = Ceiling(x0 + bx) - 0.2f;
                var banner = new[] { new Vector3(bx - 0.45f, top), new Vector3(bx + 0.45f, top), new Vector3(bx + 0.45f, top - 2f), new Vector3(bx, top - 2.4f), new Vector3(bx - 0.45f, top - 2f) };
                NeonDraw.Fill(t, "Cloth", new Vector2(bx, top - 1.05f), new Vector2(0.9f, 2.1f), new Color(0.12f, 0.06f, 0.3f, 1f), -12);
                NeonDraw.Line(t, "Banner", H(Violet, 1.4f, 0.9f), 0.05f, true, banner, -11);
                NeonDraw.Line(t, "Rune", H(Edge, 1.4f, 0.9f), 0.04f, true, new[] { new Vector3(bx, top - 0.6f), new Vector3(bx + 0.22f, top - 1.05f), new Vector3(bx, top - 1.5f), new Vector3(bx - 0.22f, top - 1.05f) }, -11);

                float lx = 5f, lt = Ceiling(x0 + lx);
                var pivot = new GameObject("Chandelier").transform;
                pivot.SetParent(t, false);
                pivot.localPosition = new Vector3(lx, lt, 0f);
                pivot.gameObject.AddComponent<Sway>().phase = index * 1.7f;
                NeonDraw.Line(pivot, "Chain", H(Stone, 1f, 0.8f), 0.04f, false, new[] { Vector3.zero, new Vector3(0f, -1.6f) }, -9);
                NeonDraw.Line(pivot, "Ring", H(Edge, 1.3f, 0.9f), 0.05f, true, Ellipse(new Vector2(0f, -1.7f), 0.7f, 0.12f), -9);
                for (int c = -1; c <= 1; c++)
                {
                    NeonDraw.Line(pivot, "Candle", H(Color.white, 1f, 0.8f), 0.05f, false, new[] { new Vector3(c * 0.5f, -1.7f), new Vector3(c * 0.5f, -1.45f) }, -9);
                    var f = Particles.DarkFlames(pivot, new Vector3(c * 0.5f, -1.35f, 0f), 5f, new Vector3(0.04f, 0.04f, 0.01f), 0.5f, 0.2f, -8);
                    var m = f.main;
                    m.startColor = new ParticleSystem.MinMaxGradient(Edge, new Color(0.35f, 0.4f, 1f));
                    m.simulationSpace = ParticleSystemSimulationSpace.Local;   // the flames sway with the chandelier
                }
            }
            return go;
        }

        /// <summary>
        /// The castle 2.5 km: a hall three floors tall (the track builds the real floors - stone slabs - and the
        /// brick ground itself). Behind them: the back wall, columns up to the vault, a torch on each column and a
        /// Gothic window on every floor, banners. No chandeliers here (the real ones are gadgets).
        /// </summary>
        GameObject BuildTall(int index)
        {
            var go = new GameObject("CastleTall" + index);
            go.transform.SetParent(transform, false);
            float x0 = index * Piece, y = Floor;
            go.transform.position = new Vector3(x0, y, 0f);
            var t = go.transform;
            var rnd = new System.Random(index * 7919 + 29);
            System.Func<Color, float, float, Color> H = (c, g, a) => NeonDraw.Hdr(c, g, a);
            const float gap = LevelGenerator.CastleLaneGap, vault = gap * 5f + 0.5f;   // (five floors high: the library tower climbs above the third)
            NeonDraw.Fill(t, "Wall", new Vector2(Piece * 0.5f, vault * 0.5f - 6f), new Vector2(Piece + 0.05f, vault + 12f), Wall, -30);
            NeonDraw.Line(t, "Vault", H(Edge, 1.2f, 0.9f), 0.07f, false, new[] { new Vector3(0f, vault), new Vector3(Piece, vault) }, -6);
            for (int k = 0; k < 2; k++)
            {
                float cx = 2f + k * 10f;
                NeonDraw.Line(t, "Column", H(Stone, 0.8f, 0.6f), 0.06f, false, new[] { new Vector3(cx - 0.35f, -6f), new Vector3(cx - 0.35f, vault) }, -12);
                NeonDraw.Line(t, "Column", H(Stone, 0.8f, 0.6f), 0.06f, false, new[] { new Vector3(cx + 0.35f, -6f), new Vector3(cx + 0.35f, vault) }, -12);
                for (int f = 0; f < 5; f++)
                {
                    float fy = f * gap;
                    NeonDraw.Line(t, "Bracket", H(Edge, 1.2f, 0.8f), 0.05f, false, new[] { new Vector3(cx + 0.35f, fy + 3.1f), new Vector3(cx + 0.6f, fy + 3.3f), new Vector3(cx + 0.6f, fy + 3.6f) }, -11);
                    var fire = Particles.DarkFlames(t, new Vector3(cx + 0.6f, fy + 3.75f, 0f), 8f, new Vector3(0.12f, 0.08f, 0.01f), 0.9f, 0.32f, -10);
                    var fm = fire.main;
                    fm.startColor = new ParticleSystem.MinMaxGradient(Edge, new Color(0.35f, 0.4f, 1f));
                }
            }
            for (int f = 0; f < 5; f++)
            {
                float fy = f * gap, wx = 7f, wy = fy + 2.2f, ww = 1.6f, wh = 2.4f;
                var arch = new List<Vector3> { new Vector3(wx - ww * 0.5f, wy), new Vector3(wx - ww * 0.5f, wy + wh) };
                for (int i = 0; i <= 8; i++) pts2(arch, wx, wy + wh, ww * 0.5f, Mathf.PI * i / 8f);
                arch.Add(new Vector3(wx + ww * 0.5f, wy));
                NeonDraw.Fill(t, "Glass", new Vector2(wx, wy + wh * 0.6f), new Vector2(ww, wh * 1.2f), new Color(0.06f, 0.08f, 0.2f, 1f), -14);
                NeonDraw.Line(t, "Window", H(Edge, 1f, 0.8f), 0.06f, true, arch.ToArray(), -12);
                NeonDraw.Line(t, "Mullion", H(Edge, 0.7f, 0.5f), 0.03f, false, new[] { new Vector3(wx, wy), new Vector3(wx, wy + wh + 0.5f) }, -12);
                if (f == 2 || rnd.NextDouble() < 0.3) NeonDraw.Line(t, "Moon", H(new Color(0.85f, 0.9f, 1f), 1.4f, 0.9f), 0.05f, true, NeonDraw.CirclePoints(new Vector2(wx + 0.35f, wy + wh * 0.75f), 0.22f, 14), -13);
                // a banner on every other floor
                if (rnd.NextDouble() < 0.5)
                {
                    float bx = 13.5f + (float)rnd.NextDouble() * 2f, top = fy + 5.6f;
                    var banner = new[] { new Vector3(bx - 0.4f, top), new Vector3(bx + 0.4f, top), new Vector3(bx + 0.4f, top - 1.8f), new Vector3(bx, top - 2.15f), new Vector3(bx - 0.4f, top - 1.8f) };
                    NeonDraw.Fill(t, "Cloth", new Vector2(bx, top - 0.95f), new Vector2(0.8f, 1.9f), new Color(0.12f, 0.06f, 0.3f, 1f), -12);
                    NeonDraw.Line(t, "Banner", H(Violet, 1.3f, 0.85f), 0.05f, true, banner, -11);
                }
            }
            return go;
        }

        static void pts2(List<Vector3> list, float cx, float baseY, float r, float a)
        {
            // half circles from both sides, raised to a point
            float x = cx - Mathf.Cos(a) * r;
            float y = baseY + Mathf.Sin(a) * r * 1.25f + (1f - Mathf.Abs(Mathf.Cos(a))) * 0.15f;
            list.Add(new Vector3(x, y));
        }

        static Vector3[] Ellipse(Vector2 c, float rx, float ry)
        {
            var p = new Vector3[16];
            for (int i = 0; i < p.Length; i++) { float a = i * Mathf.PI * 2f / p.Length; p[i] = new Vector3(c.x + Mathf.Cos(a) * rx, c.y + Mathf.Sin(a) * ry); }
            return p;
        }
    }

    /// <summary>A gentle swing (the castle's chandeliers).</summary>
    public class Sway : MonoBehaviour
    {
        public float phase;
        void Update() { transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 1.1f + phase) * 4f); }
    }
}
