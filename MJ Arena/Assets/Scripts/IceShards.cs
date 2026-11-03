using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// The ice block breaking: neon shards fly out, fall onto the ground and stay there (just a
    /// picture - they don't do anything to anyone). Spawned for your runner, bots and other
    /// players' ghosts alike.
    /// </summary>
    public class IceShards : MonoBehaviour
    {
        const int Count = 9;
        const float Life = 2f;   // gone soon: they'd only clutter the track

        struct Shard { public Transform t; public Vector2 vel; public float spin; public bool rest; public float floorY; }
        Shard[] shards;
        float age;
        LevelGenerator level;
        LineRenderer[] lines;
        SpriteRenderer[] fills;

        static readonly System.Collections.Generic.List<IceShards> Live = new System.Collections.Generic.List<IceShards>();

        /// <summary>A new track: shards from the last run would float over it, so they go.</summary>
        public static void ClearAll()
        {
            for (int i = Live.Count - 1; i >= 0; i--) if (Live[i] != null) Destroy(Live[i].gameObject);
            Live.Clear();
        }

        void OnDestroy() { Live.Remove(this); }

        public static void Spawn(Vector3 at, LevelGenerator level, float sortingBoost = 0f)
        {
            var go = new GameObject("IceShards");
            go.transform.position = at;
            var s = go.AddComponent<IceShards>();
            s.level = level;
            s.Build(at, sortingBoost);
            Live.Add(s);
        }

        void Build(Vector3 at, float sortingBoost)
        {
            var c = BoxEffects.ColorOf(BoxEffect.Freeze);
            var edge = NeonDraw.Hdr(c, 2f, 0.9f);
            var fill = new Color(c.r, c.g, c.b, 0.25f);
            shards = new Shard[Count];
            float floor = level != null ? (level.IsCastle ? level.GhostFloorAt(at.x, at.y - 0.9f) : level.GroundTopAt(at.x)) : at.y - 0.9f;
            if (float.IsNaN(floor)) floor = at.y - 0.9f;
            for (int i = 0; i < Count; i++)
            {
                var p = new GameObject("Shard");
                p.transform.SetParent(transform, false);
                // a random little triangle / quad
                int n = Random.value < 0.5f ? 3 : 4;
                var pts = new Vector3[n];
                float r = Random.Range(0.14f, 0.3f);
                for (int k = 0; k < n; k++)
                {
                    float a = k * Mathf.PI * 2f / n + Random.Range(-0.4f, 0.4f);
                    pts[k] = new Vector3(Mathf.Cos(a) * r * Random.Range(0.7f, 1.2f), Mathf.Sin(a) * r * Random.Range(0.7f, 1.2f), 0f);
                }
                NeonDraw.Line(p.transform, "Edge", edge, 0.04f, true, pts, 24);
                NeonDraw.Fill(p.transform, "Fill", Vector2.zero, new Vector2(r * 1.1f, r * 1.1f), fill, 16);
                p.transform.localPosition = new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(-0.9f, 1.0f), 0f);
                p.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                shards[i] = new Shard
                {
                    t = p.transform,
                    vel = new Vector2(Random.Range(-3.5f, 3.5f), Random.Range(2f, 6f)),
                    spin = Random.Range(-540f, 540f),
                    floorY = floor + r * 0.5f + 0.02f,
                };
            }
            lines = GetComponentsInChildren<LineRenderer>();
            fills = GetComponentsInChildren<SpriteRenderer>();
        }

        void Update()
        {
            age += Time.deltaTime;
            float dt = Time.deltaTime;
            for (int i = 0; i < shards.Length; i++)
            {
                var s = shards[i];
                if (s.t == null || s.rest) continue;
                s.vel.y -= 25f * dt;
                var pos = s.t.position + (Vector3)(s.vel * dt);
                s.t.Rotate(0f, 0f, s.spin * dt);
                if (pos.y <= s.floorY && s.vel.y < 0f)
                {
                    // land: a small bounce, then rest
                    pos.y = s.floorY;
                    if (Mathf.Abs(s.vel.y) > 1.5f) { s.vel.y = -s.vel.y * 0.3f; s.vel.x *= 0.5f; s.spin *= 0.4f; }
                    else { s.rest = true; s.vel = Vector2.zero; }
                }
                s.t.position = pos;
                shards[i] = s;
            }
            if (age > Life) Destroy(gameObject);
            else if (age > Life - 0.6f)
            {
                // fade out at the end
                float a = (Life - age) / 0.6f;
                foreach (var lr in lines) { var col = lr.startColor; col.a = a; lr.startColor = lr.endColor = col; }
                foreach (var sr in fills) { var col = sr.color; col.a = 0.25f * a; sr.color = col; }
            }
        }
    }
}
