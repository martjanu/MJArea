using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// GALAXY RUN's backdrop (developer 2026-12-01: "a galaxy, planets, the Milky Way going by, meteors - nothing
    /// repeating over the 10 km"). Drawn in code in 20 m pieces around the camera, in parallax layers like SpartaDecor:
    /// the star field (fixed to the camera), far away the Milky Way, spiral galaxies and nebulae (turning slowly),
    /// planets - a different one every ~850 m of the run, 12 kinds in a row so none comes twice in 10 km - with moons
    /// and rings, near asteroid belts, and meteors streaking across. No colliders; seeded by index (same on every machine).
    /// </summary>
    public class GalaxyDecor : MonoBehaviour
    {
        const float Piece = 20f;
        LevelGenerator level;

        class Layer
        {
            public Transform root;
            public float factor;
            public readonly Dictionary<int, GameObject> built = new Dictionary<int, GameObject>();
            public System.Func<int, Transform, GameObject> build;
        }
        readonly List<Layer> layers = new List<Layer>();
        ParticleSystem dust;
        float nextMeteor;

        public static GalaxyDecor For(LevelGenerator lv)
        {
            var d = lv.GetComponent<GalaxyDecor>();
            if (d == null) { d = lv.gameObject.AddComponent<GalaxyDecor>(); d.level = lv; d.enabled = false; }
            return d;
        }

        public void Set(bool on)
        {
            foreach (var l in layers) if (l.root != null) Destroy(l.root.gameObject);
            layers.Clear();
            if (dust != null) { Destroy(dust.gameObject); dust = null; }
            enabled = on;
            if (!on) return;
            AddLayer("GalaxySpace", 1f, BuildSpace);
            AddLayer("GalaxyFar", 0.985f, BuildFar);
            AddLayer("GalaxyPlanets", 0.93f, BuildPlanets);
            AddLayer("GalaxyRocks", 0.55f, BuildRocks);
            nextMeteor = Time.time + 1f;
        }

        void AddLayer(string name, float factor, System.Func<int, Transform, GameObject> build)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            layers.Add(new Layer { root = go.transform, factor = factor, build = build });
        }

        float Floor { get { return level.baseGroundY; } }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null || level == null) return;
            float camX = cam.transform.position.x, half = cam.orthographicSize * cam.aspect;
            foreach (var l in layers)
            {
                l.root.position = new Vector3(camX * l.factor, 0f, 0f);
                float local = camX - camX * l.factor;
                // built well beyond the screen's right edge (a ringed giant is ~18 m across), so a planet slides in
                // from the right; anything that does come up on screen (the camera jumped: a new runner to watch, the
                // pursuit start) fades in instead of popping
                int from = Mathf.FloorToInt((local - half - 30f) / Piece), to = Mathf.FloorToInt((local + half + 30f) / Piece);
                for (int i = from; i <= to; i++)
                    if (!l.built.ContainsKey(i))
                    {
                        var piece = l.build(i, l.root);
                        piece.AddComponent<FadeIn>();
                        l.built[i] = piece;
                    }
                List<int> gone = null;
                foreach (var kv in l.built) if (kv.Key < from - 1 || kv.Key > to + 1) { if (gone == null) gone = new List<int>(); gone.Add(kv.Key); }
                if (gone != null) foreach (var k in gone) { if (l.built[k] != null) Destroy(l.built[k]); l.built.Remove(k); }
            }
            // space dust streaming past (faster the faster you fly) and now and then a meteor
            if (dust == null) dust = MakeDust();
            dust.transform.position = new Vector3(camX + half + 2f, cam.transform.position.y, 0f);
            if (Time.time >= nextMeteor)
            {
                nextMeteor = Time.time + Random.Range(1.2f, 3.5f);
                Meteor.Launch(transform, new Vector2(camX + Random.Range(-half * 0.2f, half * 1.1f), cam.transform.position.y + cam.orthographicSize + 1f), Random.value < 0.25f);
            }
        }

        GameObject NewPiece(string name, int index, Transform parent, out System.Random rnd)
        {
            var go = new GameObject(name + index);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(index * Piece, 0f, 0f);
            rnd = new System.Random(index * 7919 + name.Length * 131 + 11);
            return go;
        }

        static float Rf(System.Random r, float a, float b) { return a + (float)r.NextDouble() * (b - a); }

        static Sprite softSprite;
        /// <summary>A round blob fading out to its edge (1 unit across): haze, nebulae, glows - no hard square corners.</summary>
        static Sprite SoftSprite
        {
            get
            {
                if (softSprite != null) return softSprite;
                const int n = 64;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
                tex.wrapMode = TextureWrapMode.Clamp;
                var px = new Color[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                        float d = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                        px[y * n + x] = new Color(1f, 1f, 1f, d * d * (3f - 2f * d));
                    }
                tex.SetPixels(px);
                tex.Apply();
                softSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
                return softSprite;
            }
        }

        static SpriteRenderer Soft(Transform t, string name, Vector2 c, Vector2 size, Color col, int order)
        {
            var sr = NeonDraw.Fill(t, name, c, size, col, order);
            sr.sprite = SoftSprite;
            return sr;
        }
        static Color Hex(string h) { Color c; ColorUtility.TryParseHtmlString(h, out c); return c; }

        /// <summary>A filled disc made of thin horizontal strips, lit from the top (top colour -> bottom colour).</summary>
        static void Disc(Transform t, Vector2 c, float r, Color top, Color bottom, int order, int strips = 26, Color[] bands = null)
        {
            float h = 2f * r / strips;
            for (int k = 0; k < strips; k++)
            {
                float y = -r + (k + 0.5f) * h;
                float w = 2f * Mathf.Sqrt(Mathf.Max(0f, r * r - y * y));
                Color col = Color.Lerp(bottom, top, (y + r) / (2f * r));
                if (bands != null) col = Color.Lerp(col, bands[(k / 2) % bands.Length], 0.55f);
                NeonDraw.Fill(t, "Disc", new Vector2(c.x, c.y + y), new Vector2(w, h + 0.02f), col, order);
            }
        }

        static Vector3[] Ellipse(Vector2 c, float rx, float ry, float tilt, int n = 40)
        {
            var p = new Vector3[n];
            float s = Mathf.Sin(tilt), co = Mathf.Cos(tilt);
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                float x = Mathf.Cos(a) * rx, y = Mathf.Sin(a) * ry;
                p[i] = new Vector3(c.x + x * co - y * s, c.y + x * s + y * co);
            }
            return p;
        }

        // ---------- the star field: deep space all round, stars thick and thin, a few twinkling ----------

        GameObject BuildSpace(int index, Transform parent)
        {
            System.Random rnd;
            var go = NewPiece("Space", index, parent, out rnd);
            var t = go.transform;
            float f = Floor;
            Color[] stops = { Hex("#05030C"), Hex("#0A0820"), Hex("#110A2C"), Hex("#080618"), Hex("#030208") };
            float[] at = { -14f, -2f, 8f, 20f, 36f };
            for (float y = -14f; y < 36f; y += 1f)
            {
                Color c = stops[stops.Length - 1];
                for (int k = 0; k + 1 < at.Length; k++)
                    if (y < at[k + 1]) { c = Color.Lerp(stops[k], stops[k + 1], Mathf.InverseLerp(at[k], at[k + 1], y)); break; }
                NeonDraw.Fill(t, "Band", new Vector2(Piece * 0.5f, f + y + 0.5f), new Vector2(Piece + 0.1f, 1.02f), c, -70);
            }
            for (int i = 0; i < 110; i++)
            {
                float x = Rf(rnd, 0f, Piece), y = Rf(rnd, -13f, 34f), sz = Rf(rnd, 0.04f, 0.1f);
                Color sc = rnd.NextDouble() < 0.15 ? new Color(0.7f, 0.85f, 1f) : rnd.NextDouble() < 0.1 ? new Color(1f, 0.8f, 0.6f) : Color.white;
                sc.a = Rf(rnd, 0.35f, 1f);
                var star = NeonDraw.Fill(t, "Star", new Vector2(x, f + y), new Vector2(sz, sz), sc, -68);
                if (rnd.NextDouble() < 0.15) star.gameObject.AddComponent<StarTwinkle>().seed = (float)rnd.NextDouble() * 10f;
            }
            return go;
        }

        // ---------- far: the Milky Way's band, spiral galaxies (slowly turning), nebulae in changing colours ----------

        GameObject BuildFar(int index, Transform parent)
        {
            System.Random rnd;
            var go = NewPiece("Far", index, parent, out rnd);
            var t = go.transform;
            float f = Floor;
            // the Milky Way: a broad slanted band of haze and dust, crossing the sky in a few places of the run
            if (index % 4 == 1)
            {
                Color[] haze = { new Color(0.45f, 0.4f, 0.8f, 0.07f), new Color(0.75f, 0.55f, 0.9f, 0.06f), new Color(0.9f, 0.85f, 1f, 0.05f) };
                for (int i = 0; i < 26; i++)
                {
                    float u = i / 25f, x = u * Piece, y = f + 2f + u * 14f + Rf(rnd, -1f, 1f);
                    for (int k = 0; k < 3; k++)
                        Soft(t, "MilkyWay", new Vector2(x, y), new Vector2(Rf(rnd, 3.5f, 5.5f), 2f + k * 1.8f), haze[k] * new Color(1f, 1f, 1f, 1.6f), -66);
                }
                for (int i = 0; i < 160; i++)
                {
                    float u = Rf(rnd, 0f, 1f), x = u * Piece, y = f + 2f + u * 14f + Rf(rnd, -1.8f, 1.8f);
                    NeonDraw.Fill(t, "MwStar", new Vector2(x, y), new Vector2(0.05f, 0.05f), new Color(1f, 0.95f, 1f, Rf(rnd, 0.3f, 0.9f)), -65);
                }
            }
            // a spiral galaxy, turning
            if (index % 3 == 0)
            {
                var gal = new GameObject("Spiral");
                gal.transform.SetParent(t, false);
                gal.transform.localPosition = new Vector3(Rf(rnd, 4f, Piece - 4f), f + Rf(rnd, 6.5f, 8.5f), 0f);
                gal.transform.localScale = Vector3.one * Rf(rnd, 0.6f, 0.9f);
                Color core = index % 2 == 0 ? new Color(1f, 0.85f, 0.6f) : new Color(0.7f, 0.8f, 1f);
                Color arm = index % 2 == 0 ? new Color(0.9f, 0.5f, 1f) : new Color(0.4f, 0.75f, 1f);
                for (int a = 0; a < 2; a++)
                {
                    var pts = new List<Vector3>();
                    for (int i = 0; i < 40; i++)
                    {
                        float th = i * 0.16f + a * Mathf.PI, rr = 0.15f + i * 0.055f;
                        pts.Add(new Vector3(Mathf.Cos(th) * rr, Mathf.Sin(th) * rr * 0.55f));
                    }
                    NeonDraw.Line(gal.transform, "Arm", NeonDraw.Hdr(arm, 1f, 0.35f), 0.12f, false, pts.ToArray(), -64);
                }
                Soft(gal.transform, "Glow", Vector2.zero, new Vector2(4.5f, 2.6f), new Color(arm.r, arm.g, arm.b, 0.12f), -65);
                Soft(gal.transform, "Core", Vector2.zero, new Vector2(0.9f, 0.6f), new Color(core.r, core.g, core.b, 0.9f), -63);
                gal.AddComponent<Spin>().speed = Rf(rnd, 6f, 12f) * (rnd.NextDouble() < 0.5 ? 1f : -1f);
            }
            // nebula clouds: soft overlapping blobs, the colour moves through the run (piece index)
            Color[] neb = { new Color(1f, 0.3f, 0.6f), new Color(0.3f, 0.6f, 1f), new Color(0.5f, 1f, 0.75f), new Color(1f, 0.6f, 0.25f), new Color(0.7f, 0.35f, 1f) };
            if (index % 2 == 0)
            {
                Color nc = neb[(index / 2) % neb.Length];
                float cx = Rf(rnd, 3f, Piece - 3f), cy = f + Rf(rnd, 4f, 16f);
                for (int i = 0; i < 9; i++)
                    Soft(t, "Nebula", new Vector2(cx + Rf(rnd, -3f, 3f), cy + Rf(rnd, -1.5f, 1.5f)), new Vector2(Rf(rnd, 3f, 6f), Rf(rnd, 2f, 3.5f)), new Color(nc.r, nc.g, nc.b, 0.1f), -66);
            }
            return go;
        }

        // ---------- planets: twelve kinds in a row, one every three pieces (~850 m of your run) ----------

        GameObject BuildPlanets(int index, Transform parent)
        {
            System.Random rnd;
            var go = NewPiece("Planets", index, parent, out rnd);
            if (index < 0 || index % 3 != 1) return go;
            var t = go.transform;
            float f = Floor;
            int kind = (index / 3) % 12;
            var c = new Vector2(Rf(rnd, 5f, Piece - 5f), f + Rf(rnd, 6f, 12f));
            float r = Rf(rnd, 2.2f, 4f);
            const int o = -60;
            switch (kind)
            {
                case 0:   // a ringed gas giant, sandy bands
                    Disc(t, c, r, Hex("#E8C48A"), Hex("#7A4E2A"), o, 30, new[] { Hex("#C99A5E"), Hex("#F2D9A8"), Hex("#A8743F") });
                    NeonDraw.Line(t, "Ring", NeonDraw.Hdr(Hex("#F5E1B0"), 1.2f, 0.7f), 0.12f, true, Ellipse(c, r * 1.8f, r * 0.35f, 0.25f), o + 1);
                    NeonDraw.Line(t, "Ring2", NeonDraw.Hdr(Hex("#C9A770"), 1f, 0.5f), 0.06f, true, Ellipse(c, r * 2.1f, r * 0.42f, 0.25f), o + 1);
                    break;
                case 1:   // a blue world with green land and white cloud
                    Disc(t, c, r, Hex("#3FA7FF"), Hex("#0B2F78"), o);
                    for (int i = 0; i < 7; i++) NeonDraw.Fill(t, "Land", c + new Vector2(Rf(rnd, -r * 0.6f, r * 0.6f), Rf(rnd, -r * 0.6f, r * 0.6f)), new Vector2(Rf(rnd, 0.4f, 1.2f), Rf(rnd, 0.3f, 0.7f)), new Color(0.25f, 0.75f, 0.35f, 0.85f), o + 1);
                    for (int i = 0; i < 5; i++) NeonDraw.Fill(t, "Cloud", c + new Vector2(Rf(rnd, -r * 0.7f, r * 0.7f), Rf(rnd, -r * 0.7f, r * 0.7f)), new Vector2(Rf(rnd, 0.6f, 1.6f), 0.12f), new Color(1f, 1f, 1f, 0.7f), o + 2);
                    break;
                case 2:   // a red desert planet with two little moons
                    Disc(t, c, r * 0.8f, Hex("#E0643A"), Hex("#5A1A10"), o);
                    Disc(t, c + new Vector2(r * 1.4f, r * 0.7f), r * 0.18f, Hex("#BBBBBB"), Hex("#555555"), o, 10);
                    Disc(t, c + new Vector2(-r * 1.2f, r * 0.9f), r * 0.12f, Hex("#AAAAAA"), Hex("#444444"), o, 8);
                    break;
                case 3:   // an ice planet: pale cyan with cracks
                    Disc(t, c, r, Hex("#DFF8FF"), Hex("#4E9DB8"), o);
                    for (int i = 0; i < 6; i++)
                    {
                        var a = c + new Vector2(Rf(rnd, -r * 0.6f, r * 0.6f), Rf(rnd, -r * 0.6f, r * 0.6f));
                        NeonDraw.Line(t, "Crack", new Color(0.4f, 0.75f, 0.95f, 0.8f), 0.04f, false, new[] { (Vector3)a, (Vector3)(a + new Vector2(Rf(rnd, -0.8f, 0.8f), Rf(rnd, -0.5f, 0.5f))), (Vector3)(a + new Vector2(Rf(rnd, -1.2f, 1.2f), Rf(rnd, -0.8f, 0.8f))) }, o + 1);
                    }
                    break;
                case 4:   // a lava world: dark with glowing cracks
                    Disc(t, c, r * 0.9f, Hex("#3A1410"), Hex("#120505"), o);
                    for (int i = 0; i < 9; i++)
                    {
                        var a = c + new Vector2(Rf(rnd, -r * 0.6f, r * 0.6f), Rf(rnd, -r * 0.6f, r * 0.6f));
                        NeonDraw.Line(t, "Lava", NeonDraw.Hdr(new Color(1f, 0.45f, 0.1f), 1.8f, 0.9f), 0.06f, false, new[] { (Vector3)a, (Vector3)(a + new Vector2(Rf(rnd, -0.9f, 0.9f), Rf(rnd, -0.6f, 0.6f))) }, o + 1);
                    }
                    NeonDraw.Line(t, "Heat", NeonDraw.Hdr(new Color(1f, 0.35f, 0.1f), 1f, 0.25f), 0.3f, true, SpartaLook.Circle(c, r * 0.95f, 36), o - 1);
                    break;
                case 5:   // a violet giant with a tilted ring of ice
                    Disc(t, c, r * 1.1f, Hex("#B07CFF"), Hex("#2E1666"), o, 30, new[] { Hex("#8B5CF6"), Hex("#C4A2FF"), Hex("#6D3FD8") });
                    NeonDraw.Line(t, "Ring", NeonDraw.Hdr(Hex("#A8E9FF"), 1.4f, 0.6f), 0.1f, true, Ellipse(c, r * 2f, r * 0.5f, -0.5f), o + 1);
                    break;
                case 6:   // a grey moon full of craters, close by
                    Disc(t, c, r * 1.2f, Hex("#C8C8C8"), Hex("#4A4A50"), o);
                    for (int i = 0; i < 10; i++)
                        NeonDraw.Line(t, "Crater", new Color(0.35f, 0.35f, 0.4f, 0.8f), 0.05f, true, SpartaLook.Circle(c + new Vector2(Rf(rnd, -r * 0.8f, r * 0.8f), Rf(rnd, -r * 0.8f, r * 0.8f)), Rf(rnd, 0.15f, 0.5f), 12), o + 1);
                    break;
                case 7:   // a binary pair: a hot blue star and its orange companion
                    Disc(t, c, r * 0.5f, Hex("#E8F4FF"), Hex("#7FB8FF"), o, 16);
                    NeonDraw.Line(t, "Corona", NeonDraw.Hdr(new Color(0.6f, 0.8f, 1f), 1.5f, 0.3f), 0.5f, true, SpartaLook.Circle(c, r * 0.65f, 30), o - 1);
                    Disc(t, c + new Vector2(r * 1.3f, -r * 0.4f), r * 0.35f, Hex("#FFC46B"), Hex("#C0561A"), o, 14);
                    break;
                case 8:   // a teal ocean world with storm swirls
                    Disc(t, c, r, Hex("#3EE6C8"), Hex("#0B4F5A"), o, 26, new[] { Hex("#2BC4B0"), Hex("#58F0D6") });
                    for (int i = 0; i < 3; i++)
                        NeonDraw.Line(t, "Storm", new Color(1f, 1f, 1f, 0.55f), 0.05f, true, Ellipse(c + new Vector2(Rf(rnd, -r * 0.5f, r * 0.5f), Rf(rnd, -r * 0.5f, r * 0.5f)), Rf(rnd, 0.3f, 0.6f), Rf(rnd, 0.15f, 0.3f), Rf(rnd, -0.5f, 0.5f), 16), o + 1);
                    break;
                case 9:   // a black hole: a dark disc in a burning accretion ring
                    NeonDraw.Line(t, "Disk", NeonDraw.Hdr(new Color(1f, 0.55f, 0.2f), 2f, 0.8f), 0.25f, true, Ellipse(c, r * 1.6f, r * 0.35f, 0.15f), o);
                    NeonDraw.Line(t, "Disk2", NeonDraw.Hdr(new Color(1f, 0.85f, 0.5f), 1.6f, 0.5f), 0.1f, true, Ellipse(c, r * 1.25f, r * 0.27f, 0.15f), o);
                    Disc(t, c, r * 0.6f, Hex("#000000"), Hex("#000000"), o + 1, 16);
                    NeonDraw.Line(t, "Lens", NeonDraw.Hdr(new Color(1f, 0.7f, 0.35f), 1.6f, 0.7f), 0.08f, true, SpartaLook.Circle(c, r * 0.66f, 30), o + 2);
                    break;
                case 10:  // a green-gold gas giant with a great storm eye
                    Disc(t, c, r * 1.15f, Hex("#D8E87A"), Hex("#4F6A1E"), o, 30, new[] { Hex("#B9CF55"), Hex("#E9F2A0"), Hex("#8FA83A") });
                    NeonDraw.Line(t, "Eye", new Color(0.9f, 0.45f, 0.25f, 0.9f), 0.12f, true, Ellipse(c + new Vector2(r * 0.3f, -r * 0.3f), r * 0.3f, r * 0.17f, 0f, 20), o + 1);
                    break;
                default:  // a pink crystal planet with a halo
                    Disc(t, c, r * 0.85f, Hex("#FF9BD2"), Hex("#7A1E55"), o);
                    for (int i = 0; i < 6; i++)
                    {
                        var a = c + new Vector2(Rf(rnd, -r * 0.5f, r * 0.5f), Rf(rnd, -r * 0.5f, r * 0.5f));
                        NeonDraw.Line(t, "Crystal", NeonDraw.Hdr(new Color(1f, 0.8f, 1f), 1.4f, 0.8f), 0.05f, true, new[] { (Vector3)(a + new Vector2(0f, 0.3f)), (Vector3)(a + new Vector2(0.15f, 0f)), (Vector3)(a + new Vector2(0f, -0.3f)), (Vector3)(a + new Vector2(-0.15f, 0f)) }, o + 1);
                    }
                    NeonDraw.Line(t, "Halo", NeonDraw.Hdr(new Color(1f, 0.5f, 0.85f), 1.2f, 0.35f), 0.2f, true, SpartaLook.Circle(c, r, 36), o - 1);
                    break;
            }
            // a thin lit rim on the round ones (not the black hole)
            if (kind != 9 && kind != 7) NeonDraw.Line(t, "Rim", new Color(1f, 1f, 1f, 0.25f), 0.05f, true, SpartaLook.Circle(c, kind == 6 ? r * 1.2f : kind == 5 ? r * 1.1f : kind == 10 ? r * 1.15f : kind == 2 ? r * 0.8f : kind == 4 ? r * 0.9f : kind == 11 ? r * 0.85f : r, 40), o + 3);
            return go;
        }

        // ---------- near: asteroid belts drifting by, some tumbling ----------

        GameObject BuildRocks(int index, Transform parent)
        {
            System.Random rnd;
            var go = NewPiece("Rocks", index, parent, out rnd);
            if (rnd.NextDouble() < 0.45) return go;
            var t = go.transform;
            float f = Floor;
            int n = rnd.Next(2, 6);
            for (int i = 0; i < n; i++)
            {
                var rock = new GameObject("Asteroid");
                rock.transform.SetParent(t, false);
                // above the high lane or far below the low one: never over the lanes themselves
                float y = rnd.NextDouble() < 0.6 ? Rf(rnd, 6.5f, 11f) : Rf(rnd, -6f, -2.5f);
                rock.transform.localPosition = new Vector3(Rf(rnd, 0f, Piece), f + y, 0f);
                float s = Rf(rnd, 0.2f, 0.7f);
                var pts = new Vector3[7];
                for (int k = 0; k < 7; k++)
                {
                    float a = k * Mathf.PI * 2f / 7f, rr = s * Rf(rnd, 0.7f, 1.15f);
                    pts[k] = new Vector3(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr);
                }
                NeonDraw.Line(rock.transform, "Rock", new Color(0.55f, 0.5f, 0.6f, 0.9f), 0.05f, true, pts, -50);
                NeonDraw.Fill(rock.transform, "RockFill", Vector2.zero, new Vector2(s * 1.2f, s * 1.2f), new Color(0.12f, 0.1f, 0.16f, 0.95f), -51);
                rock.AddComponent<Spin>().speed = Rf(rnd, -40f, 40f);
            }
            return go;
        }

        ParticleSystem MakeDust()
        {
            var go = new GameObject("SpaceDust");
            go.transform.SetParent(transform, false);
            var ps = Particles.DarkFlames(go.transform, Vector3.zero, 14f, new Vector3(0.5f, 10f, 0.01f), 3f, 0.06f, 25);
            var main = ps.main;
            main.startColor = new Color(0.7f, 0.85f, 1f, 0.5f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(-12f, -7f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
            return ps;
        }
    }

    /// <summary>A newly built backdrop piece fades in (its sprites and lines from clear to their own colour).</summary>
    public class FadeIn : MonoBehaviour
    {
        const float Seconds = 0.8f;
        SpriteRenderer[] sprites; LineRenderer[] lines;
        Color[] spriteCol; Color[] lineStart, lineEnd;
        float age;

        void Start()
        {
            sprites = GetComponentsInChildren<SpriteRenderer>();
            lines = GetComponentsInChildren<LineRenderer>();
            spriteCol = new Color[sprites.Length];
            for (int i = 0; i < sprites.Length; i++) spriteCol[i] = sprites[i].color;
            lineStart = new Color[lines.Length]; lineEnd = new Color[lines.Length];
            for (int i = 0; i < lines.Length; i++) { lineStart[i] = lines[i].startColor; lineEnd[i] = lines[i].endColor; }
            Apply(0f);
        }

        void Update()
        {
            age += Time.deltaTime;
            float k = Mathf.Clamp01(age / Seconds);
            Apply(k * k * (3f - 2f * k));
            if (k >= 1f) Destroy(this);
        }

        void Apply(float a)
        {
            for (int i = 0; i < sprites.Length; i++) if (sprites[i] != null) { var c = spriteCol[i]; c.a *= a; sprites[i].color = c; }
            for (int i = 0; i < lines.Length; i++)
                if (lines[i] != null)
                {
                    var c0 = lineStart[i]; c0.a *= a; var c1 = lineEnd[i]; c1.a *= a;
                    lines[i].startColor = c0; lines[i].endColor = c1;
                }
        }
    }

    /// <summary>Turns a decoration slowly (degrees a second): spiral galaxies, tumbling asteroids.</summary>
    public class Spin : MonoBehaviour
    {
        public float speed = 10f;
        void Update() { transform.Rotate(0f, 0f, speed * Time.deltaTime); }
    }

    /// <summary>A meteor streaking down across the sky with a glowing tail, then gone.</summary>
    public class Meteor : MonoBehaviour
    {
        Vector3 vel;
        float life;
        LineRenderer tail;

        public static void Launch(Transform parent, Vector2 from, bool big)
        {
            var go = new GameObject("Meteor");
            go.transform.SetParent(parent, false);
            go.transform.position = from;
            var m = go.AddComponent<Meteor>();
            float sp = big ? Random.Range(10f, 14f) : Random.Range(16f, 24f);
            m.vel = new Vector3(-Random.Range(0.6f, 1f), -Random.Range(0.35f, 0.6f), 0f).normalized * sp;
            m.life = Random.Range(1.2f, 2f);
            Color c = big ? new Color(1f, 0.6f, 0.3f) : new Color(0.8f, 0.9f, 1f);
            float len = big ? 2.2f : 1.4f;
            m.tail = NeonDraw.Line(go.transform, "Tail", NeonDraw.Hdr(c, big ? 2f : 1.5f, 0.8f), big ? 0.12f : 0.05f, false,
                new[] { Vector3.zero, -m.vel.normalized * len }, -45);
            m.tail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            if (big) NeonDraw.Fill(go.transform, "Head", Vector2.zero, new Vector2(0.22f, 0.22f), new Color(1f, 0.85f, 0.6f, 1f), -44);
        }

        void Update()
        {
            transform.position += vel * Time.deltaTime;
            life -= Time.deltaTime;
            if (life <= 0f) Destroy(gameObject);
        }
    }
}
