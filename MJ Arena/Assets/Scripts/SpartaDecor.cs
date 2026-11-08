using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// SPARTA's backdrop (SPARTA_MAP_SPEC.md section 2), drawn in code in 20 m pieces around the camera, in parallax
    /// layers (the further, the slower): the dusk sky, far mountains with the Persian camp's fires and Xerxes' gold tent,
    /// the sea with Persian banners, and near the ruined Phocian wall with resting Spartans and campfires; embers drift
    /// across. Dim and desaturated so the lane reads; no colliders. The same pieces on every machine (seeded by index).
    /// </summary>
    public class SpartaDecor : MonoBehaviour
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
        ParticleSystem embers;
        int lastStep = -1;

        public static SpartaDecor For(LevelGenerator lv)
        {
            var d = lv.GetComponent<SpartaDecor>();
            if (d == null) { d = lv.gameObject.AddComponent<SpartaDecor>(); d.level = lv; d.enabled = false; }
            return d;
        }

        public void Set(bool on)
        {
            foreach (var l in layers) if (l.root != null) Destroy(l.root.gameObject);
            layers.Clear();
            if (embers != null) { Destroy(embers.gameObject); embers = null; }
            enabled = on;
            if (!on) return;
            AddLayer("SpartaSky", 1f, BuildSky);
            AddLayer("SpartaFar", 0.88f, BuildFar);
            AddLayer("SpartaMid", 0.6f, BuildMid);
            AddLayer("SpartaNear", 0.3f, BuildNear);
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
                float local = camX - camX * l.factor;   // where the camera is in the layer's own coordinates
                int from = Mathf.FloorToInt((local - half - 4f) / Piece), to = Mathf.FloorToInt((local + half + 4f) / Piece);
                for (int i = from; i <= to; i++) if (!l.built.ContainsKey(i)) l.built[i] = l.build(i, l.root);
                List<int> gone = null;
                foreach (var kv in l.built) if (kv.Key < from - 1 || kv.Key > to + 1) { if (gone == null) gone = new List<int>(); gone.Add(kv.Key); }
                if (gone != null) foreach (var k in gone) { if (l.built[k] != null) Destroy(l.built[k]); l.built.Remove(k); }
            }
            // the march: a soft stomp + shield rattle on every step while you run on the shield road
            int step = Mathf.FloorToInt(RunClock.Now / SpartaLook.Step);
            if (step != lastStep)
            {
                lastStep = step;
                var g = MJArena.Net.MultiplayerGame.Instance;
                var gc = g != null && g.runner != null && g.runner.IsRunning ? g.runner.GroundCollider : null;
                if (gc != null && gc.GetComponent<PhalanxBlock>() != null)
                {
                    SpartaSound.Play(Sfx.PassStep, Sfx.Land, 0.5f);
                    Particles.Burst(g.runner.transform.position + new Vector3(0f, -0.9f, 0f), SpartaLook.RoadEdge, 4, 1.2f, 0.18f, 0.4f, Particles.Tex.Smoke);
                }
            }
            // embers drifting across the screen, following the camera
            if (embers == null) embers = MakeEmbers();
            embers.transform.position = new Vector3(camX + half + 2f, cam.transform.position.y, 0f);
        }

        GameObject NewPiece(string name, int index, Transform parent, out System.Random rnd)
        {
            var go = new GameObject(name + index);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(index * Piece, 0f, 0f);
            rnd = new System.Random(index * 7919 + name.Length * 131 + 7);   // the same scenery on every machine
            return go;
        }

        static float Rf(System.Random r, float a, float b) { return a + (float)r.NextDouble() * (b - a); }

        // ---------- the sky: near-black violet above, the dusk band low on the horizon ----------

        GameObject BuildSky(int index, Transform parent)
        {
            System.Random rnd;
            var go = NewPiece("Sky", index, parent, out rnd);
            var t = go.transform;
            float f = Floor;
            NeonDraw.Fill(t, "Top", new Vector2(Piece * 0.5f, f + 30f), new Vector2(Piece + 0.1f, 40f), SpartaLook.SkyTop, -60);
            // the dusk: bands growing warmer down to the horizon (behind the mountains)
            for (int i = 0; i < 6; i++)
            {
                float k = i / 5f;   // 0 = top band, 1 = at the horizon
                Color c = Color.Lerp(SpartaLook.SkyTop, SpartaLook.Dusk, k * k * 0.9f);
                NeonDraw.Fill(t, "Dusk" + i, new Vector2(Piece * 0.5f, f + 10f - i * 1.6f - 0.8f), new Vector2(Piece + 0.1f, 1.65f), c, -59);
            }
            NeonDraw.Fill(t, "Low", new Vector2(Piece * 0.5f, f - 10f), new Vector2(Piece + 0.1f, 25f), SpartaLook.Dark, -60);
            return go;
        }

        // ---------- far: mountains, the Persian camp's thousand fires, now and then Xerxes' tent ----------

        GameObject BuildFar(int index, Transform parent)
        {
            System.Random rnd;
            var go = NewPiece("Far", index, parent, out rnd);
            var t = go.transform;
            float f = Floor + 2.4f;
            // a jagged ridge: narrow columns along a smooth wave (the same everywhere: global x), a dim edge on top
            var ridge = new List<Vector3>();
            for (float x = 0f; x <= Piece + 0.01f; x += 0.5f)
            {
                float gx = index * Piece + x;
                float h = 2.2f + 1.3f * Mathf.Sin(gx * 0.11f) + 0.8f * Mathf.Sin(gx * 0.37f + 1.3f) + 0.35f * Mathf.Sin(gx * 1.3f);
                if (x < Piece) NeonDraw.Fill(t, "Mountain", new Vector2(x + 0.25f, f + h * 0.5f - 0.5f), new Vector2(0.52f, h + 1f), SpartaLook.Cliffs, -55);
                ridge.Add(new Vector3(x, f + h - 0.02f));
            }
            NeonDraw.Line(t, "Ridge", NeonDraw.Hdr(SpartaLook.Dusk, 0.8f, 0.7f), 0.04f, false, ridge.ToArray(), -54);
            // the camp: tiny warm dots along the foot of the mountains
            Color fire = NeonDraw.Hdr(SpartaLook.Ember, 1.3f, 0.8f);
            for (int i = 0; i < 26; i++)
                NeonDraw.Fill(t, "Campfire", new Vector2(Rf(rnd, 0f, Piece), f + Rf(rnd, -0.3f, 0.6f)), new Vector2(0.09f, 0.09f), fire, -54);
            if (rnd.NextDouble() < 0.15)
            {
                float tx = Rf(rnd, 3f, Piece - 3f);
                NeonDraw.Line(t, "Tent", NeonDraw.Hdr(SpartaLook.Gold, 1.2f, 0.7f), 0.06f, true,
                    new[] { new Vector3(tx - 0.8f, f), new Vector3(tx, f + 1f), new Vector3(tx + 0.8f, f) }, -54);
            }
            return go;
        }

        // ---------- mid: the sea at the foot of the cliffs, small moving highlights, Persian banners ----------

        GameObject BuildMid(int index, Transform parent)
        {
            System.Random rnd;
            var go = NewPiece("Mid", index, parent, out rnd);
            var t = go.transform;
            float f = Floor;
            NeonDraw.Fill(t, "Sea", new Vector2(Piece * 0.5f, f + 1.3f), new Vector2(Piece + 0.05f, 2.2f), SpartaLook.Sea, -50);
            for (int i = 0; i < 6; i++)
            {
                float x = Rf(rnd, 0f, Piece), y = f + Rf(rnd, 0.5f, 2.1f);
                var l = NeonDraw.Line(t, "Wave", NeonDraw.Hdr(SpartaLook.SeaHigh, 0.9f, 0.6f), 0.04f, false, new[] { new Vector3(x, y), new Vector3(x + Rf(rnd, 0.4f, 1.2f), y) }, -49);
                l.gameObject.AddComponent<SeaShimmer>().seed = (float)rnd.NextDouble() * 10f;
            }
            if (rnd.NextDouble() < 0.4)
            {
                float x = Rf(rnd, 2f, Piece - 2f), y = f + 2.4f;
                NeonDraw.Line(t, "Pole", NeonDraw.Hdr(SpartaLook.Stone, 0.6f), 0.04f, false, new[] { new Vector3(x, y), new Vector3(x, y + 1.8f) }, -48);
                NeonDraw.Fill(t, "Banner", new Vector2(x + 0.3f, y + 1.55f), new Vector2(0.55f, 0.45f), new Color(0.3f, 0.07f, 0.09f, 0.8f), -48);
            }
            return go;
        }

        // ---------- near: the ruined Phocian wall, resting Spartans with spears up, campfires ----------

        GameObject BuildNear(int index, Transform parent)
        {
            System.Random rnd;
            var go = NewPiece("Near", index, parent, out rnd);
            var t = go.transform;
            float f = Floor;
            Color stone = new Color(0.17f, 0.13f, 0.11f, 1f), edge = NeonDraw.Hdr(SpartaLook.RoadEdge, 0.6f, 0.6f);
            for (float x = 0f; x < Piece; )
            {
                float w = Rf(rnd, 0.8f, 1.8f), h = rnd.NextDouble() < 0.3 ? 0f : Rf(rnd, 0.4f, 2.2f);
                if (h > 0f)
                {
                    NeonDraw.Fill(t, "Wall", new Vector2(x + w * 0.5f, f + h * 0.5f), new Vector2(w - 0.05f, h), stone, -45);
                    NeonDraw.Line(t, "WallTop", edge, 0.03f, false, new[] { new Vector3(x, f + h), new Vector3(x + w - 0.05f, f + h) }, -44);
                }
                x += w;
            }
            int sitting = rnd.Next(0, 3);
            for (int i = 0; i < sitting; i++) SpartaLook.Hoplite(t, new Vector2(Rf(rnd, 1f, Piece - 1f), f + 0.1f), 1.3f, -43);
            if (rnd.NextDouble() < 0.35)
            {
                var fire = Particles.DarkFlames(t, new Vector3(Rf(rnd, 2f, Piece - 2f), f + 0.2f, 0f), 10f, new Vector3(0.3f, 0.1f, 0.01f), 0.7f, 0.25f, -42);
                var m = fire.main; m.startColor = new Color(1f, 0.55f, 0.2f, 0.7f);
            }
            return go;
        }

        ParticleSystem MakeEmbers()
        {
            var go = new GameObject("Embers");
            go.transform.SetParent(transform, false);
            var ps = Particles.DarkFlames(go.transform, Vector3.zero, 6f, new Vector3(0.5f, 9f, 0.01f), 6f, 0.12f, 30);
            var main = ps.main;
            main.startColor = new Color(1f, 0.55f, 0.24f, 0.4f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(-5f, -3f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.2f, 0.6f);
            return ps;
        }
    }

    /// <summary>A small highlight on the far sea that fades in and out.</summary>
    public class SeaShimmer : MonoBehaviour
    {
        public float seed;
        LineRenderer lr;
        void Awake() { lr = GetComponent<LineRenderer>(); }
        void Update()
        {
            if (lr == null) return;
            float a = 0.25f + 0.35f * (0.5f + 0.5f * Mathf.Sin(Time.time * 1.3f + seed));
            var c = SpartaLook.SeaHigh; c.a = a;
            lr.startColor = lr.endColor = c;
        }
    }
}
